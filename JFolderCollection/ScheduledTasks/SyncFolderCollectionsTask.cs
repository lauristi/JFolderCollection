using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using JFolderCollection.Models;
using JFolderCollection.Services;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace JFolderCollection.ScheduledTasks
{
    /// <summary>
    /// Tarefa agendada nativa do Jellyfin para criar e atualizar coleções baseadas em pastas em segundo plano.
    /// </summary>
    public class SyncFolderCollectionsTask : IScheduledTask
    {
        private readonly ICollectionSyncService _syncService;
        private readonly ILogger<SyncFolderCollectionsTask> _logger;

        /// <summary>
        /// Inicializa uma nova instância de <see cref="SyncFolderCollectionsTask"/>.
        /// </summary>
        /// <param name="syncService">Serviço de sincronização de coleções.</param>
        /// <param name="logger">Instância de logger.</param>
        public SyncFolderCollectionsTask(
            ICollectionSyncService syncService,
            ILogger<SyncFolderCollectionsTask> logger)
        {
            _syncService = syncService;
            _logger = logger;
        }

        /// <inheritdoc />
        public string Name => "Sincronizar Coleções por Pastas";

        /// <inheritdoc />
        public string Key => "JFolderCollectionSyncTask";

        /// <inheritdoc />
        public string Description => "Cria ou atualiza coleções no Jellyfin com base na estrutura de pastas configurada no plugin JFolderCollection.";

        /// <inheritdoc />
        public string Category => "JFolderCollection";

        /// <inheritdoc />
        public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
        {
            var config = Plugin.Instance?.Configuration;
            if (config is null || string.IsNullOrWhiteSpace(config.BaseFolderPath))
            {
                _logger.LogWarning("Tarefa '{TaskName}' ignorada: caminho base não configurado.", Name);
                progress.Report(100);
                return;
            }

            var request = new CreateCollectionRequest
            {
                BaseFolderPath = config.BaseFolderPath,
                PosterFolderPath = config.PosterFolderPath,
                CurrentPrefix = config.PrefixAtual,
                NewPrefix = config.PrefixNovo,
                DeleteAll = config.ApagarTudo,
                OnlyNew = config.OnlyNew
            };

            var result = await _syncService
                .SyncCollectionsAsync(request, progress, cancellationToken)
                .ConfigureAwait(false);

            _logger.LogInformation("Tarefa '{TaskName}' finalizada: {Message}", Name, result.Message);
        }

        /// <inheritdoc />
        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        {
            return Array.Empty<TaskTriggerInfo>();
        }
    }
}
