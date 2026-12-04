using System;
using System.IO;
using System.Net.Mime;
using System.Threading;
using System.Threading.Tasks;
using JFolderCollection.Models;
using JFolderCollection.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace JFolderCollection.Controllers
{
    /// <summary>
    /// Controller administrativo responsável pelas operações HTTP do plugin JFolderCollection.
    /// </summary>
    [ApiController]
    [Route("Plugin/Folder")]
    [Produces(MediaTypeNames.Application.Json)]
    [Authorize(Policy = "RequiresElevation")]
    public class MainController : ControllerBase
    {
        private readonly ILogger<MainController> _logger;
        private readonly ICollectionSyncService _syncService;

        /// <summary>
        /// Inicializa uma nova instância de <see cref="MainController"/>.
        /// </summary>
        /// <param name="logger">Instância de logger.</param>
        /// <param name="syncService">Serviço de sincronização e inspeção de pastas.</param>
        public MainController(
            ILogger<MainController> logger,
            ICollectionSyncService syncService)
        {
            _logger = logger;
            _syncService = syncService;
        }

        /// <summary>
        /// Retorna a lista de subpastas diretas de um diretório.
        /// </summary>
        /// <param name="path">Caminho físico opcional; utiliza o configurado no plugin quando omitido.</param>
        /// <param name="cancellationToken">Token de cancelamento da requisição HTTP.</param>
        /// <returns>Lista ordenada de nomes das subpastas encontradas.</returns>
        [HttpGet("Subfolders")]
        public IActionResult GetSubfolders([FromQuery] string? path = null, CancellationToken cancellationToken = default)
        {
            try
            {
                var subfolders = _syncService.GetSubfolders(path, cancellationToken);
                return Ok(subfolders);
            }
            catch (DirectoryNotFoundException ex)
            {
                return NotFound(new { Message = ex.Message });
            }
            catch (OperationCanceledException)
            {
                return StatusCode(499, new { Message = "Operação cancelada." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao listar subpastas em: {Path}", path);
                return StatusCode(500, new { Message = ex.Message });
            }
        }

        /// <summary>
        /// Detecta arquivos de vídeo duplicados (mesmo nome base) recursivamente em subpastas.
        /// </summary>
        /// <param name="path">Caminho físico opcional; utiliza o configurado no plugin quando omitido.</param>
        /// <param name="cancellationToken">Token de cancelamento da requisição HTTP.</param>
        /// <returns>Resumo contendo o total de arquivos analisados e os grupos duplicados.</returns>
        [HttpGet("DuplicateMovies")]
        public IActionResult GetDuplicateMovies([FromQuery] string? path = null, CancellationToken cancellationToken = default)
        {
            try
            {
                var result = _syncService.FindDuplicateMovies(path, cancellationToken);
                return Ok(result);
            }
            catch (DirectoryNotFoundException ex)
            {
                return NotFound(new { Message = ex.Message });
            }
            catch (OperationCanceledException)
            {
                return StatusCode(499, new { Message = "Operação cancelada." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao buscar duplicados em: {Path}", path);
                return StatusCode(500, new { Message = ex.Message });
            }
        }

        /// <summary>
        /// Cria ou atualiza coleções no Jellyfin com base na estrutura de pastas informada.
        /// </summary>
        /// <param name="request">Parâmetros de processamento enviados pela interface administrativa.</param>
        /// <param name="cancellationToken">Token de cancelamento da requisição HTTP.</param>
        /// <returns>Resumo estatístico das coleções criadas, atualizadas, puladas e vazias.</returns>
        [HttpPost("CreateCollections")]
        public async Task<IActionResult> CreateCollections(
            [FromBody] CreateCollectionRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request is null)
            {
                return BadRequest(new { Message = "Corpo da requisição inválido." });
            }

            try
            {
                var result = await _syncService
                    .SyncCollectionsAsync(request, progress: null, cancellationToken)
                    .ConfigureAwait(false);

                return Ok(result);
            }
            catch (DirectoryNotFoundException ex)
            {
                return NotFound(new { Message = ex.Message });
            }
            catch (OperationCanceledException)
            {
                return StatusCode(499, new { Message = "Operação cancelada." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro crítico durante criação de coleções.");
                return StatusCode(500, new { Message = ex.Message });
            }
        }
    }
}
