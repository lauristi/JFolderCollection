using System.Collections.Generic;

namespace JFolderCollection.Models
{
    /// <summary>
    /// Resultado da busca por arquivos de vídeo duplicados em um diretório.
    /// </summary>
    public class DuplicateMoviesResult
    {
        /// <summary>
        /// Obtém ou define o total de arquivos de vídeo analisados.
        /// </summary>
        public int TotalMoviesScanned { get; set; }

        /// <summary>
        /// Obtém ou define a lista de grupos de filmes duplicados encontrados.
        /// </summary>
        public IReadOnlyList<DuplicateMovieGroup> Duplicates { get; set; } = new List<DuplicateMovieGroup>();
    }

    /// <summary>
    /// Representa um conjunto de arquivos de vídeo com o mesmo nome base.
    /// </summary>
    public class DuplicateMovieGroup
    {
        /// <summary>
        /// Obtém ou define o nome do arquivo de vídeo sem extensão.
        /// </summary>
        public string MovieName { get; set; } = string.Empty;

        /// <summary>
        /// Obtém ou define a quantidade de ocorrências encontradas.
        /// </summary>
        public int Count { get; set; }

        /// <summary>
        /// Obtém ou define os caminhos completos de cada ocorrência encontrada.
        /// </summary>
        public IReadOnlyList<string> Locations { get; set; } = new List<string>();
    }
}
