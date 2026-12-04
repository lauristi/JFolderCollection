using MediaBrowser.Model.Plugins;

namespace JFolderCollection.Configuration
{
    /// <summary>
    /// Estrutura de dados persistida pelo Jellyfin em XML para o plugin JFolderCollection.
    /// </summary>
    public class PluginConfiguration : BasePluginConfiguration
    {
        /// <summary>
        /// Caminho físico do diretório raiz onde as pastas de coleções estão organizadas.
        /// Cada subpasta representa uma coleção; cada subpasta dentro dela representa um filme.
        /// </summary>
        public string BaseFolderPath { get; set; } = string.Empty;

        /// <summary>
        /// Caminho físico do diretório de posters.
        /// Cada imagem (.png, .jpg, .jpeg ou .webp) deve ter o mesmo nome base que a pasta da coleção correspondente.
        /// </summary>
        public string PosterFolderPath { get; set; } = string.Empty;

        /// <summary>
        /// Prefixo inicial a ser encontrado no início do nome da pasta.
        /// Deixe vazio para desabilitar a substituição de prefixo.
        /// </summary>
        public string PrefixAtual { get; set; } = string.Empty;

        /// <summary>
        /// Texto pelo qual o <see cref="PrefixAtual"/> será substituído.
        /// Deixe vazio junto com <see cref="PrefixAtual"/> preenchido para remover o prefixo.
        /// </summary>
        public string PrefixNovo { get; set; } = string.Empty;

        /// <summary>
        /// Se verdadeiro, apaga todas as coleções existentes antes de criar as novas.
        /// ATENÇÃO: operação destrutiva e irreversível.
        /// </summary>
        public bool ApagarTudo { get; set; } = false;

        /// <summary>
        /// Se verdadeiro, apenas cria coleções para pastas que ainda não possuem
        /// uma coleção correspondente na biblioteca do Jellyfin.
        /// </summary>
        public bool OnlyNew { get; set; } = true;
    }
}
