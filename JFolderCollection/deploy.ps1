[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration,

    [string]$ServerHost,
    [string]$SshUser,
    [int]$SshPort = 0,
    [string]$SshKeyPath,
    [string]$RemotePluginDir,
    [string]$ContainerName,
    [switch]$UseSudo,
    [switch]$SkipBuild,
    [switch]$NoRestart,
    [switch]$IncludePdb,
    [string]$ConfigFile = (Join-Path $PSScriptRoot 'deploy.config.json')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function ConvertTo-ShSingleQuoted {
    param([Parameter(Mandatory = $true)][string]$Value)
    return "'" + ($Value -replace "'", "'\''") + "'"
}

function Invoke-ExternalCommand {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [Parameter(Mandatory = $true)][string[]]$Arguments
    )

    & $FilePath @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Falha ao executar '$FilePath' (código de saída $LASTEXITCODE)."
    }
}

# 1. Carrega configuração local (deploy.config.json), se existir
$cfg = $null
if (Test-Path -LiteralPath $ConfigFile) {
    $cfg = Get-Content -LiteralPath $ConfigFile -Raw -Encoding UTF8 | ConvertFrom-Json
}

function Resolve-Setting {
    param(
        [string]$ParamValue,
        [object]$ConfigObject,
        [string]$PropertyName,
        [string]$DefaultValue = ''
    )

    if (-not [string]::IsNullOrWhiteSpace($ParamValue)) {
        return $ParamValue
    }

    if ($null -ne $ConfigObject -and $null -ne $ConfigObject.PSObject.Properties[$PropertyName]) {
        $val = [string]$ConfigObject.$PropertyName
        if (-not [string]::IsNullOrWhiteSpace($val)) {
            return $val
        }
    }

    return $DefaultValue
}

$resolvedConfiguration = Resolve-Setting -ParamValue $Configuration -ConfigObject $cfg -PropertyName 'configuration' -DefaultValue 'Release'
$resolvedHost          = Resolve-Setting -ParamValue $ServerHost -ConfigObject $cfg -PropertyName 'serverHost'
$resolvedUser          = Resolve-Setting -ParamValue $SshUser -ConfigObject $cfg -PropertyName 'sshUser'
$resolvedKeyPath       = Resolve-Setting -ParamValue $SshKeyPath -ConfigObject $cfg -PropertyName 'sshKeyPath'
$resolvedRemoteDir     = Resolve-Setting -ParamValue $RemotePluginDir -ConfigObject $cfg -PropertyName 'remotePluginDir'
$resolvedContainer     = Resolve-Setting -ParamValue $ContainerName -ConfigObject $cfg -PropertyName 'containerName' -DefaultValue 'jellyfin'

$resolvedPort = $SshPort
if ($resolvedPort -le 0) {
    if ($null -ne $cfg -and $null -ne $cfg.PSObject.Properties['sshPort'] -and [int]$cfg.sshPort -gt 0) {
        $resolvedPort = [int]$cfg.sshPort
    } else {
        $resolvedPort = 22
    }
}

$resolvedUseSudo = $UseSudo.IsPresent
if (-not $resolvedUseSudo -and $null -ne $cfg -and $null -ne $cfg.PSObject.Properties['useSudo']) {
    $resolvedUseSudo = [bool]$cfg.useSudo
}

$resolvedIncludePdb = $IncludePdb.IsPresent
if (-not $resolvedIncludePdb -and $resolvedConfiguration -eq 'Debug') {
    $resolvedIncludePdb = $true
}

# 2. Validações iniciais
foreach ($tool in @('ssh', 'scp')) {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) {
        throw "Ferramenta '$tool' não encontrada no PATH. Instale o cliente OpenSSH do Windows."
    }
}

if ([string]::IsNullOrWhiteSpace($resolvedHost)) {
    throw "Informe 'serverHost' em '$ConfigFile' ou passe -ServerHost."
}
if ([string]::IsNullOrWhiteSpace($resolvedUser) -or $resolvedUser -eq 'SEU_USUARIO_UBUNTU') {
    throw "Configure 'sshUser' em '$ConfigFile' (ou passe -SshUser) com seu usuário SSH do Ubuntu."
}
if ([string]::IsNullOrWhiteSpace($resolvedRemoteDir)) {
    throw "Informe 'remotePluginDir' em '$ConfigFile' ou passe -RemotePluginDir."
}

$projectFile = Join-Path $PSScriptRoot 'JFolderCollection.csproj'

# 3. Compilação
if (-not $SkipBuild) {
    Write-Host "[1/4] Compilando JFolderCollection ($resolvedConfiguration)..." -ForegroundColor Cyan
    Invoke-ExternalCommand -FilePath 'dotnet' -Arguments @('build', $projectFile, '-c', $resolvedConfiguration)
} else {
    Write-Host "[1/4] Compilação ignorada (-SkipBuild)." -ForegroundColor DarkGray
}

$outputDir = Join-Path $PSScriptRoot "bin\$resolvedConfiguration\net9.0"
$dllPath   = Join-Path $outputDir 'JFolderCollection.dll'
$pdbPath   = Join-Path $outputDir 'JFolderCollection.pdb'
$metaPath  = Join-Path $outputDir 'meta.json'
$thumbPath = Join-Path $outputDir 'plugin-thumbnail.png'

if (-not (Test-Path -LiteralPath $dllPath)) {
    throw "DLL não encontrada em '$dllPath'. Execute o build antes de implantar."
}

# 4. Montagem dos argumentos SSH/SCP
$sshBaseArgs = @('-p', $resolvedPort.ToString())
$scpBaseArgs = @('-P', $resolvedPort.ToString())

if (-not [string]::IsNullOrWhiteSpace($resolvedKeyPath)) {
    if (-not (Test-Path -LiteralPath $resolvedKeyPath)) {
        throw "Chave SSH não encontrada em '$resolvedKeyPath'."
    }
    $sshBaseArgs += @('-i', $resolvedKeyPath)
    $scpBaseArgs += @('-i', $resolvedKeyPath)
}

$remoteTarget = "$resolvedUser@$resolvedHost"

# Lista de artefatos a transferir via /tmp (evita erro de permissão em volumes root do Docker)
$filesToDeploy = @(
    @{ Local = $dllPath; Name = 'JFolderCollection.dll' }
)

if (Test-Path -LiteralPath $metaPath) {
    $filesToDeploy += @{ Local = $metaPath; Name = 'meta.json' }
}

if (Test-Path -LiteralPath $thumbPath) {
    $filesToDeploy += @{ Local = $thumbPath; Name = 'plugin-thumbnail.png' }
}

if ($resolvedIncludePdb -and (Test-Path -LiteralPath $pdbPath)) {
    $filesToDeploy += @{ Local = $pdbPath; Name = 'JFolderCollection.pdb' }
}

# 5. Upload via SCP para /tmp
Write-Host "[2/4] Enviando artefatos para ${remoteTarget}:/tmp/..." -ForegroundColor Cyan
foreach ($item in $filesToDeploy) {
    $tmpRemote = "/tmp/$($item.Name)"
    Write-Host "      -> $($item.Name)" -ForegroundColor DarkCyan
    Invoke-ExternalCommand -FilePath 'scp' -Arguments ($scpBaseArgs + @($item.Local, "${remoteTarget}:${tmpRemote}"))
}

# 6. Movimentação atômica para a pasta de plugins + restart do container Docker
$sudoPrefix = if ($resolvedUseSudo) { 'sudo ' } else { '' }
$remoteBase = $resolvedRemoteDir.TrimEnd('/')
$qRemoteDir = ConvertTo-ShSingleQuoted $resolvedRemoteDir
$qContainer = ConvertTo-ShSingleQuoted $resolvedContainer

$remoteCommands = @(
    'set -euo pipefail',
    "${sudoPrefix}mkdir -p $qRemoteDir"
)

foreach ($item in $filesToDeploy) {
    $qTmp  = ConvertTo-ShSingleQuoted "/tmp/$($item.Name)"
    $qDest = ConvertTo-ShSingleQuoted "$remoteBase/$($item.Name)"
    $remoteCommands += "${sudoPrefix}mv -f $qTmp $qDest"
    $remoteCommands += "${sudoPrefix}chmod 644 $qDest"
}

if (-not $NoRestart) {
    $remoteCommands += "${sudoPrefix}docker restart $qContainer"
    $remoteCommands += "${sudoPrefix}docker ps --filter name=$qContainer --format 'Container: {{.Names}} | Status: {{.Status}}'"
}

$remoteScript = ($remoteCommands -join '; ')
$sshExecArgs  = @()
if ($resolvedUseSudo) {
    $sshExecArgs += '-t'
}
$sshExecArgs += $sshBaseArgs
$sshExecArgs += @($remoteTarget, "bash -c $(ConvertTo-ShSingleQuoted $remoteScript)")

Write-Host "[3/4] Instalando arquivos em '$resolvedRemoteDir'..." -ForegroundColor Cyan
if (-not $NoRestart) {
    Write-Host "[4/4] Reiniciando container Docker '$resolvedContainer'..." -ForegroundColor Cyan
} else {
    Write-Host "[4/4] Restart do container ignorado (-NoRestart)." -ForegroundColor DarkGray
}

Invoke-ExternalCommand -FilePath 'ssh' -Arguments $sshExecArgs

Write-Host "Implantação concluída com sucesso. Lembre-se de usar Ctrl+F5 na página do plugin." -ForegroundColor Green
