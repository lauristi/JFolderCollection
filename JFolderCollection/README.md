# JFolderCollection

Plugin para **Jellyfin 10.11+** que cria e mantém coleções (`BoxSet`) automaticamente a partir da estrutura física de pastas no servidor, com vínculo automático de posters, regra de normalização de prefixos, tarefa agendada nativa e ferramentas de diagnóstico integradas à interface administrativa.

---

## Requisitos

- **Jellyfin Server:** `10.11.0` ou superior
- **SDK para compilação:** [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- **Pré-requisito de biblioteca:** os filmes já devem estar indexados na biblioteca do Jellyfin para que sejam associados às coleções.

---

## Funcionalidades

- **Criação e atualização de coleções por pastas:** cada subpasta direta do diretório base representa uma coleção; cada subpasta interna representa um filme.
- **Execução incremental ou completa:**
  - Com **Criar apenas novas coleções** marcado, coleções já existentes são preservadas e puladas.
  - Quando desmarcado, novos filmes encontrados nas pastas são adicionados às coleções existentes via `ICollectionManager.AddToCollectionAsync`, sem gerar coleções duplicadas.
  - Opção destrutiva opcional (**Apagar todas as coleções antes de criar**) para reconstrução total das coleções na biblioteca (os arquivos físicos no disco permanecem intactos).
- **Normalização de prefixos (`Buscar por` / `Substituir por`):** permite manter pastas sem acentos ou caracteres especiais no disco (ex.: `Colecao Harry Potter`) enquanto o Jellyfin exibe o nome formatado (`Coleção Harry Potter`), ou remover um prefixo deixando **Substituir por** vazio. Inclui prévia em tempo real na tela de configuração.
- **Vínculo automático de posters:** associa automaticamente imagens `.png`, `.jpg`, `.jpeg` ou `.webp` (case-insensitive) nomeadas com o nome original da pasta da coleção.
- **Seletor de diretórios compatível com Jellyfin 10.11:** modal nativo independente de módulos AMD legados, compatível com servidores Linux, Docker e Windows via endpoints `/Environment/*` do Jellyfin.
- **Ferramentas de diagnóstico:**
  - **Listar Pastas:** pré-visualiza todas as pastas encontradas já com a regra de prefixo aplicada.
  - **Buscar Duplicados:** varre recursivamente os vídeos e identifica arquivos com o mesmo nome base em múltiplos caminhos.
- **Tarefa Agendada nativa (`IScheduledTask`):** disponível em **Painel → Tarefas Agendadas → JFolderCollection → Sincronizar Coleções por Pastas**, permitindo execução em segundo plano e agendamento direto pelo Jellyfin.
- **Segurança administrativa:** todos os endpoints do plugin exigem privilégios elevados (`RequiresElevation`).

---

## Estrutura Esperada de Pastas

### 1. Diretório de Coleções (`BaseFolderPath`)

```text
/caminho/para/Colecoes/
├── Colecao Harry Potter/
│   ├── Harry Potter e a Pedra Filosofal (2001)/
│   │   └── Harry Potter e a Pedra Filosofal.mkv
│   └── Harry Potter e a Camara Secreta (2002)/
│       └── Harry Potter e a Camara Secreta.mkv
└── Colecao Matrix/
    ├── Matrix (1999)/
    │   └── Matrix.mp4
    └── Matrix Reloaded (2003)/
        └── Matrix Reloaded.mp4
```

**Extensões de vídeo suportadas:** `.mkv`, `.mp4`, `.avi`, `.mov`, `.wmv`, `.m4v`, `.flv`, `.webm`, `.mpg`, `.mpeg`.

### 2. Diretório de Posters (`PosterFolderPath` — opcional)

```text
/caminho/para/Posters/
├── Colecao Harry Potter.png
└── Colecao Matrix.jpg
```

- O arquivo de imagem deve possuir o **mesmo nome original da pasta da coleção** (independentemente da regra de prefixo aplicada ao nome exibido no Jellyfin).
- **Extensões de imagem suportadas:** `.png`, `.jpg`, `.jpeg`, `.webp` (prioridade nesta ordem caso existam múltiplas extensões para a mesma pasta).

---

## Compilação

Execute na pasta do projeto:

```powershell
dotnet build -c Release
```

Os artefatos prontos para implantação serão gerados em `bin\Release\net9.0\`:

- `JFolderCollection.dll`
- `meta.json`
- `plugin-thumbnail.png`

---

## Instalação no Jellyfin

### Instalação Manual (Linux / Docker / Windows)

1. Crie a pasta do plugin no diretório de plugins do Jellyfin (ex.: `/config/plugins/JFolderCollection/` no container, ou o volume montado no host).
2. Copie os três arquivos gerados em `bin\Release\net9.0\` diretamente para a raiz dessa pasta (sem subpasta `Images`):
   ```text
   <jellyfin-config>/plugins/JFolderCollection/
   ├── JFolderCollection.dll
   ├── meta.json
   └── plugin-thumbnail.png
   ```
3. Reinicie o servidor Jellyfin (em Docker: `docker restart jellyfin`).
4. Acesse **Painel → Plugins → JFolderCollection → Configurações** e faça um recarregamento forçado (`Ctrl+F5`) no navegador.

> **Nota sobre instalação manual (*sideload*):** o banner *"Ocorreu um erro ao obter os detalhes do plugin no repositório."* na página de resumo do plugin é comportamento padrão do Jellyfin para plugins não publicados em um repositório remoto e não afeta o funcionamento.

### Implantação Automatizada (Windows → Ubuntu / Docker via SSH)

O projeto inclui [deploy.ps1](deploy.ps1) para compilar, enviar os arquivos via OpenSSH (`scp`/`ssh`) e reiniciar o container Docker automaticamente.

1. Copie [deploy.config.example.json](deploy.config.example.json) para `deploy.config.json` (arquivo já ignorado no `.gitignore`) e preencha os dados do seu servidor:
   ```json
   {
     "serverHost": "192.168.0.100",
     "sshUser": "seu-usuario",
     "sshPort": 22,
     "sshKeyPath": "",
     "remotePluginDir": "/caminho/do/host/jellyfin/config/plugins/JFolderCollection",
     "containerName": "jellyfin",
     "useSudo": false,
     "configuration": "Release"
   }
   ```
2. Execute a implantação:
   ```powershell
   # Compila em Release, envia DLL/meta.json/thumbnail e reinicia o container
   .\deploy.ps1

   # Alternativa integrada ao MSBuild (opt-in)
   dotnet build -c Release -p:DeployOnBuild=true
   ```
3. Parâmetros opcionais úteis:
   ```powershell
   .\deploy.ps1 -Configuration Debug   # Compila em Debug e envia também o .pdb
   .\deploy.ps1 -NoRestart             # Apenas copia os arquivos sem reiniciar o container
   .\deploy.ps1 -SkipBuild             # Implanta a última compilação já existente
   .\deploy.ps1 -UseSudo               # Usa sudo no servidor remoto para mover arquivos e reiniciar o Docker
   ```

---

## Configuração e Uso

Na página de configuração do plugin (**Painel → Plugins → JFolderCollection → Configurações**):

1. **Diretórios do Servidor:** selecione o **Caminho da Coleção de Filmes** e (opcionalmente) o **Caminho dos Posters** usando o botão **Procurar...**.
2. **Regras de Processamento:**
   - **Buscar por (Prefixo):** texto exato verificado apenas no início do nome da pasta (ex.: `Colecao`).
   - **Substituir por:** texto substituto no Jellyfin (ex.: `Coleção`). Deixe em branco para remover o prefixo.
   - Confira o resultado na **Prévia** exibida abaixo dos campos ou clicando em **Listar Pastas**.
3. **Salvar e Executar:**
   - Clique em **Salvar Configurações** para persistir as opções (também utilizadas pela tarefa agendada).
   - Clique em **Executar Criação de Coleções** para processar imediatamente e visualizar os contadores (`Criadas`, `Atualizadas`, `Puladas`, `Sem filmes`, `Total de pastas`).
4. **Execução Agendada (Opcional):**
   - Acesse **Painel → Tarefas Agendadas → JFolderCollection → Sincronizar Coleções por Pastas** para rodar em segundo plano ou adicionar gatilhos periódicos.

---

## Endpoints da API

Todos os endpoints exigem autenticação de administrador (`Policy = "RequiresElevation"`):

| Método | Rota | Descrição |
| :--- | :--- | :--- |
| `GET` | `/Plugin/Folder/Subfolders?path=...` | Lista as subpastas diretas de um diretório. |
| `GET` | `/Plugin/Folder/DuplicateMovies?path=...` | Busca recursivamente arquivos de vídeo com nomes duplicados. |
| `POST` | `/Plugin/Folder/CreateCollections` | Executa a criação/atualização das coleções e agenda o scan da biblioteca. |

---

## Estrutura do Projeto

```text
JFolderCollection/
├── Configuration/
│   ├── PluginConfiguration.cs         # Configurações persistidas em XML pelo Jellyfin
│   └── configPage.html                # Interface administrativa embutida (EmbeddedResource)
├── Controllers/
│   └── MainController.cs              # API REST administrativa (/Plugin/Folder/*)
├── Images/
│   ├── plugin-icon.png
│   └── plugin-thumbnail.png           # Thumbnail do plugin
├── Model/
│   ├── CollectionSyncResult.cs        # DTO de resumo estatístico da sincronização
│   ├── CreateCollectionRequest.cs     # DTO da requisição de criação de coleções
│   └── DuplicateMoviesResult.cs       # DTO do relatório de vídeos duplicados
├── ScheduledTasks/
│   └── SyncFolderCollectionsTask.cs   # Tarefa agendada nativa (IScheduledTask)
├── Services/
│   ├── ICollectionSyncService.cs      # Contrato de negócio e inspeção de pastas
│   └── CollectionSyncService.cs       # Implementação da lógica de coleções, posters e duplicados
├── Plugin.cs                          # Ponto de entrada do plugin (BasePlugin / IHasWebPages)
├── PluginServiceRegistrator.cs        # Registro de DI (IPluginServiceRegistrator)
├── JFolderCollection.csproj           # Definição do projeto .NET 9 / Jellyfin 10.11
├── meta.json                          # Metadados locais do plugin (owner, versão, thumbnail)
├── deploy.ps1                         # Script de implantação automatizada via SSH/SCP + Docker
└── deploy.config.example.json         # Modelo de configuração local para o deploy.ps1
```

---

## Solução de Problemas

- **Interface desatualizada após atualizar a DLL:** reinicie o container do Jellyfin e pressione `Ctrl+F5` na página do plugin para limpar o cache do `configPage.html`.
- **Pastas reportadas em `Sem filmes`:** verifique se a biblioteca de filmes do Jellyfin já escaneou os arquivos naquele caminho exato (em Docker, o caminho configurado no plugin deve corresponder ao caminho **dentro do container**, como configurado na biblioteca do Jellyfin).
- **Conflito ao carregar o plugin:** certifique-se de que a pasta do plugin no Jellyfin contenha apenas `JFolderCollection.dll`, `meta.json` e `plugin-thumbnail.png` (remova eventuais DLLs residuais do servidor de builds antigos).
