using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using JFolderCollection.Configuration;
using JFolderCollection.Models;
using MediaBrowser.Controller.Collections;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;

namespace JFolderCollection.Services
{
    /// <summary>
    /// Implementação padrão de <see cref="ICollectionSyncService"/>.
    /// </summary>
    public class CollectionSyncService : ICollectionSyncService
    {
        private static readonly HashSet<string> SupportedVideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".mkv", ".mp4", ".avi", ".mov", ".wmv", ".m4v", ".flv", ".webm", ".mpg", ".mpeg"
        };

        private static readonly string[] SupportedPosterExtensions =
        {
            ".png", ".jpg", ".jpeg", ".webp"
        };

        private static readonly EnumerationOptions RecursiveSafeEnumeration = new()
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true
        };

        private static readonly EnumerationOptions TopLevelSafeEnumeration = new()
        {
            RecurseSubdirectories = false,
            IgnoreInaccessible = true
        };

        private readonly ILogger<CollectionSyncService> _logger;
        private readonly ICollectionManager _collectionManager;
        private readonly ILibraryManager _libraryManager;

        /// <summary>
        /// Inicializa uma nova instância de <see cref="CollectionSyncService"/>.
        /// </summary>
        /// <param name="logger">Instância de logger.</param>
        /// <param name="collectionManager">Gerenciador de coleções do Jellyfin.</param>
        /// <param name="libraryManager">Gerenciador de biblioteca do Jellyfin.</param>
        public CollectionSyncService(
            ILogger<CollectionSyncService> logger,
            ICollectionManager collectionManager,
            ILibraryManager libraryManager)
        {
            _logger = logger;
            _collectionManager = collectionManager;
            _libraryManager = libraryManager;
        }

        private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

        /// <inheritdoc />
        public IReadOnlyList<string> GetSubfolders(string? path, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var targetPath = ResolveAndValidateDirectory(path, Config.BaseFolderPath);

            var subfolders = Directory
                .EnumerateDirectories(targetPath, "*", TopLevelSafeEnumeration)
                .Select(Path.GetFileName)
                .Where(name => !string.IsNullOrEmpty(name))
                .Select(name => name!)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            _logger.LogInformation("Listando {Count} subpastas em: {Path}", subfolders.Count, targetPath);
            return subfolders;
        }

        /// <inheritdoc />
        public DuplicateMoviesResult FindDuplicateMovies(string? path, CancellationToken cancellationToken = default)
        {
            var targetPath = ResolveAndValidateDirectory(path, Config.BaseFolderPath);

            var allMovies = new List<(string FileName, string FullPath)>();

            foreach (var file in Directory.EnumerateFiles(targetPath, "*", RecursiveSafeEnumeration))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!IsVideoFile(file))
                {
                    continue;
                }

                allMovies.Add((Path.GetFileNameWithoutExtension(file), file));
            }

            var duplicates = allMovies
                .GroupBy(m => m.FileName, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => new DuplicateMovieGroup
                {
                    MovieName = g.Key,
                    Count = g.Count(),
                    Locations = g.Select(m => m.FullPath).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList()
                })
                .OrderBy(d => d.MovieName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            _logger.LogInformation(
                "Scan de duplicados concluído em '{Path}': {Total} vídeos analisados, {Groups} grupos duplicados.",
                targetPath,
                allMovies.Count,
                duplicates.Count);

            return new DuplicateMoviesResult
            {
                TotalMoviesScanned = allMovies.Count,
                Duplicates = duplicates
            };
        }

        /// <inheritdoc />
        public async Task<CollectionSyncResult> SyncCollectionsAsync(
            CreateCollectionRequest request,
            IProgress<double>? progress = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            cancellationToken.ThrowIfCancellationRequested();

            _logger.LogInformation(
                "Iniciando sincronização de coleções. OnlyNew={OnlyNew}, DeleteAll={DeleteAll}",
                request.OnlyNew,
                request.DeleteAll);

            var basePath = ResolveAndValidateDirectory(request.BaseFolderPath, Config.BaseFolderPath);
            var postersPath = ResolveTargetPath(request.PosterFolderPath, Config.PosterFolderPath);

            if (request.DeleteAll)
            {
                _logger.LogWarning("Apagando todas as coleções existentes conforme solicitado.");
                DeleteAllCollections(cancellationToken);
            }

            var existingCollections = LoadExistingCollections();
            var posterIndex = BuildPosterIndex(postersPath);

            var collectionFolders = Directory
                .EnumerateDirectories(basePath, "*", TopLevelSafeEnumeration)
                .Select(p => new { FullPath = p, FolderName = Path.GetFileName(p) })
                .Where(x => !string.IsNullOrEmpty(x.FolderName))
                .OrderBy(x => x.FolderName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int created = 0;
            int updated = 0;
            int skipped = 0;
            int empty = 0;
            int total = collectionFolders.Count;

            for (int i = 0; i < total; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var folder = collectionFolders[i];
                var originalFolderName = folder.FolderName!;
                var collectionName = ApplyPrefixRule(originalFolderName, request.CurrentPrefix, request.NewPrefix);

                existingCollections.TryGetValue(collectionName, out var existingBoxSet);

                if (request.OnlyNew && existingBoxSet is not null)
                {
                    _logger.LogInformation("Pulando '{Name}': coleção já existe.", collectionName);
                    skipped++;
                    ReportProgress(progress, i + 1, total);
                    continue;
                }

                var movieGuids = CollectMoviesFromCollectionFolder(folder.FullPath, cancellationToken);
                if (movieGuids.Count == 0)
                {
                    _logger.LogWarning(
                        "Pasta '{Name}' ignorada: nenhum filme indexado na biblioteca do Jellyfin foi encontrado.",
                        collectionName);
                    empty++;
                    ReportProgress(progress, i + 1, total);
                    continue;
                }

                if (existingBoxSet is not null)
                {
                    _logger.LogInformation(
                        "Atualizando coleção existente '{Name}' com {Count} filmes.",
                        collectionName,
                        movieGuids.Count);

                    await _collectionManager
                        .AddToCollectionAsync(existingBoxSet.Id, movieGuids)
                        .ConfigureAwait(false);

                    await AddImageToCollectionAsync(existingBoxSet, originalFolderName, posterIndex, cancellationToken)
                        .ConfigureAwait(false);

                    updated++;
                }
                else
                {
                    _logger.LogInformation(
                        "Criando coleção '{Name}' com {Count} filmes.",
                        collectionName,
                        movieGuids.Count);

                    var collection = await _collectionManager.CreateCollectionAsync(new CollectionCreationOptions
                    {
                        Name = collectionName,
                        ItemIdList = movieGuids.Select(id => id.ToString("N")).ToArray()
                    }).ConfigureAwait(false);

                    existingCollections[collectionName] = collection;

                    await AddImageToCollectionAsync(collection, originalFolderName, posterIndex, cancellationToken)
                        .ConfigureAwait(false);

                    created++;
                }

                ReportProgress(progress, i + 1, total);
            }

            if (created > 0 || updated > 0 || request.DeleteAll)
            {
                TriggerLibraryScan();
            }

            progress?.Report(100);

            var message =
                $"Processamento finalizado. {created} criadas, {updated} atualizadas, {skipped} puladas, {empty} sem filmes indexados.";

            _logger.LogInformation(
                "Sincronização concluída. Criadas={Created}, Atualizadas={Updated}, Puladas={Skipped}, Vazias={Empty}, Total={Total}",
                created,
                updated,
                skipped,
                empty,
                total);

            return new CollectionSyncResult
            {
                Message = message,
                Created = created,
                Updated = updated,
                Skipped = skipped,
                Empty = empty,
                Total = total
            };
        }

        private Dictionary<string, BoxSet> LoadExistingCollections()
        {
            var boxSets = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { BaseItemKind.BoxSet },
                Recursive = true
            }).OfType<BoxSet>();

            var result = new Dictionary<string, BoxSet>(StringComparer.OrdinalIgnoreCase);
            foreach (var boxSet in boxSets)
            {
                if (!string.IsNullOrWhiteSpace(boxSet.Name) && !result.ContainsKey(boxSet.Name))
                {
                    result[boxSet.Name] = boxSet;
                }
            }

            return result;
        }

        private void DeleteAllCollections(CancellationToken cancellationToken)
        {
            var collections = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { BaseItemKind.BoxSet },
                Recursive = true
            }).OfType<BoxSet>().ToList();

            _logger.LogWarning("Apagando {Count} coleções existentes.", collections.Count);

            foreach (var collection in collections)
            {
                cancellationToken.ThrowIfCancellationRequested();

                _libraryManager.DeleteItem(collection, new DeleteOptions
                {
                    DeleteFileLocation = false
                });
            }
        }

        private List<Guid> CollectMoviesFromCollectionFolder(string folderPath, CancellationToken cancellationToken)
        {
            var movieIds = new HashSet<Guid>();

            foreach (var movieFolder in Directory.EnumerateDirectories(folderPath, "*", TopLevelSafeEnumeration))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var movie = FindMovieInFolder(movieFolder, cancellationToken);
                if (movie is not null)
                {
                    movieIds.Add(movie.Id);
                }
            }

            return movieIds.ToList();
        }

        private Movie? FindMovieInFolder(string movieFolderPath, CancellationToken cancellationToken)
        {
            foreach (var file in Directory.EnumerateFiles(movieFolderPath, "*", RecursiveSafeEnumeration))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!IsVideoFile(file))
                {
                    continue;
                }

                if (_libraryManager.FindByPath(file, false) is Movie movie)
                {
                    return movie;
                }
            }

            return null;
        }

        private Dictionary<string, string> BuildPosterIndex(string postersPath)
        {
            var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(postersPath) || !Directory.Exists(postersPath))
            {
                return index;
            }

            var priority = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < SupportedPosterExtensions.Length; i++)
            {
                priority[SupportedPosterExtensions[i]] = i;
            }

            foreach (var file in Directory.EnumerateFiles(postersPath, "*", TopLevelSafeEnumeration))
            {
                var ext = Path.GetExtension(file);
                if (!priority.TryGetValue(ext, out var extRank))
                {
                    continue;
                }

                var key = Path.GetFileNameWithoutExtension(file);
                if (string.IsNullOrWhiteSpace(key))
                {
                    continue;
                }

                if (!index.TryGetValue(key, out var existingFile)
                    || extRank < priority[Path.GetExtension(existingFile)])
                {
                    index[key] = file;
                }
            }

            return index;
        }

        private async Task AddImageToCollectionAsync(
            BoxSet collection,
            string originalFolderName,
            IReadOnlyDictionary<string, string> posterIndex,
            CancellationToken cancellationToken)
        {
            try
            {
                if (!posterIndex.TryGetValue(originalFolderName, out var sourceImagePath))
                {
                    _logger.LogDebug("Poster não encontrado para '{Name}'.", originalFolderName);
                    return;
                }

                var collectionFolder = collection.Path;
                if (string.IsNullOrWhiteSpace(collectionFolder))
                {
                    _logger.LogWarning("Caminho de metadados indisponível para a coleção '{Name}'.", collection.Name);
                    return;
                }

                if (!Directory.Exists(collectionFolder))
                {
                    Directory.CreateDirectory(collectionFolder);
                }

                foreach (var supportedExt in SupportedPosterExtensions)
                {
                    if (File.Exists(Path.Combine(collectionFolder, "poster" + supportedExt)))
                    {
                        return;
                    }
                }

                var targetExt = Path.GetExtension(sourceImagePath).ToLowerInvariant();
                var destImagePath = Path.Combine(collectionFolder, "poster" + targetExt);

                await using var sourceStream = new FileStream(
                    sourceImagePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    bufferSize: 81920,
                    useAsync: true);

                await using var destStream = new FileStream(
                    destImagePath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    useAsync: true);

                await sourceStream.CopyToAsync(destStream, cancellationToken).ConfigureAwait(false);
                _logger.LogInformation("Poster aplicado à coleção '{Name}': {Path}", collection.Name, destImagePath);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao copiar poster para a coleção '{Name}'.", collection.Name);
            }
        }

        private void TriggerLibraryScan()
        {
            try
            {
                _libraryManager.QueueLibraryScan();
                _logger.LogInformation("Library scan agendado com sucesso.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao agendar library scan.");
            }
        }

        private string ResolveAndValidateDirectory(string? requestedPath, string? configuredPath)
        {
            var resolved = ResolveTargetPath(requestedPath, configuredPath);
            if (string.IsNullOrWhiteSpace(resolved) || !Directory.Exists(resolved))
            {
                _logger.LogWarning("Diretório inválido ou não encontrado: '{Path}'", resolved);
                throw new DirectoryNotFoundException($"Diretório não encontrado: '{resolved}'");
            }

            return Path.GetFullPath(resolved);
        }

        private static string ResolveTargetPath(string? queryPath, string? configPath)
            => !string.IsNullOrWhiteSpace(queryPath) ? queryPath.Trim() : (configPath?.Trim() ?? string.Empty);

        private static string ApplyPrefixRule(string folderName, string? currentPrefix, string? newPrefix)
        {
            if (string.IsNullOrEmpty(currentPrefix)
                || !folderName.StartsWith(currentPrefix, StringComparison.Ordinal))
            {
                return folderName;
            }

            var updated = string.Concat(newPrefix ?? string.Empty, folderName.AsSpan(currentPrefix.Length));
            return string.IsNullOrWhiteSpace(updated) ? folderName : updated;
        }

        private static bool IsVideoFile(string filePath)
        {
            var ext = Path.GetExtension(filePath);
            return !string.IsNullOrEmpty(ext) && SupportedVideoExtensions.Contains(ext);
        }

        private static void ReportProgress(IProgress<double>? progress, int processed, int total)
        {
            if (progress is null || total <= 0)
            {
                return;
            }

            progress.Report(Math.Min(99.0, (double)processed / total * 100.0));
        }
    }
}
