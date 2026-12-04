using JFolderCollection.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace JFolderCollection
{
    /// <summary>
    /// Registra os serviços do plugin JFolderCollection no container de injeção de dependência do Jellyfin.
    /// </summary>
    public class PluginServiceRegistrator : IPluginServiceRegistrator
    {
        /// <inheritdoc />
        public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
        {
            serviceCollection.AddSingleton<ICollectionSyncService, CollectionSyncService>();
        }
    }
}
