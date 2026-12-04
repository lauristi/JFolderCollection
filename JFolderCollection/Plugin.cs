using System;
using System.Collections.Generic;
using JFolderCollection.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace JFolderCollection
{
    /// <summary>
    /// Classe principal do plugin JFolderCollection.
    /// Gerencia a integração com o servidor Jellyfin e a exposição da interface administrativa.
    /// </summary>
    public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
    {
        /// <summary>
        /// Inicializa uma nova instância da classe <see cref="Plugin"/>.
        /// </summary>
        /// <param name="applicationPaths">Caminhos internos da aplicação Jellyfin.</param>
        /// <param name="xmlSerializer">Serializador XML utilizado pelo Jellyfin para persistência da configuração.</param>
        public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
            : base(applicationPaths, xmlSerializer)
        {
            Instance = this;
        }

        /// <summary>
        /// Instância singleton ativa do plugin, utilizada para acesso à configuração persistida.
        /// </summary>
        public static Plugin? Instance { get; private set; }

        /// <inheritdoc />
        public override string Name => "JFolderCollection";

        /// <inheritdoc />
        /// <remarks>
        /// GUID fixo — nunca alterar após o primeiro deploy para preservar configurações salvas.
        /// </remarks>
        public override Guid Id => Guid.Parse("c7b8d1b3-41d9-4a19-b04e-f43534455342");

        /// <inheritdoc />
        public override string Description => "Plugin para criar e gerenciar coleções no Jellyfin a partir da estrutura de pastas.";

        /// <inheritdoc />
        public IEnumerable<PluginPageInfo> GetPages()
        {
            return new[]
            {
                new PluginPageInfo
                {
                    Name = Name,
                    EmbeddedResourcePath = $"{GetType().Namespace}.Configuration.configPage.html"
                }
            };
        }
    }
}
