using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using JFolderCollection.Models;

namespace JFolderCollection.Services
{
    /// <summary>
    /// Serviço responsável por inspeção de pastas, detecção de duplicados e sincronização de coleções no Jellyfin.
    /// </summary>
    public interface ICollectionSyncService
    {
        /// <summary>
        /// Lista os nomes das subpastas diretas de um diretório.
        /// </summary>
        /// <param name="path">Caminho opcional; quando vazio, utiliza o caminho salvo na configuração do plugin.</param>
        /// <param name="cancellationToken">Token de cancelamento da operação.</param>
        /// <returns>Lista ordenada de nomes das subpastas encontradas.</returns>
        IReadOnlyList<string> GetSubfolders(string? path, CancellationToken cancellationToken = default);

        /// <summary>
        /// Analisa recursivamente um diretório em busca de arquivos de vídeo com o mesmo nome base.
        /// </summary>
        /// <param name="path">Caminho opcional; quando vazio, utiliza o caminho salvo na configuração do plugin.</param>
        /// <param name="cancellationToken">Token de cancelamento da operação.</param>
        /// <returns>Resultado consolidado contendo o total escaneado e os grupos duplicados.</returns>
        DuplicateMoviesResult FindDuplicateMovies(string? path, CancellationToken cancellationToken = default);

        /// <summary>
        /// Cria ou atualiza coleções no Jellyfin com base na estrutura de pastas informada.
        /// </summary>
        /// <param name="request">Parâmetros de execução da sincronização.</param>
        /// <param name="progress">Progresso opcional (0 a 100) para integração com tarefas agendadas.</param>
        /// <param name="cancellationToken">Token de cancelamento da operação.</param>
        /// <returns>Resumo estatístico da execução.</returns>
        Task<CollectionSyncResult> SyncCollectionsAsync(
            CreateCollectionRequest request,
            IProgress<double>? progress = null,
            CancellationToken cancellationToken = default);
    }
}
