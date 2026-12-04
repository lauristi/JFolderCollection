namespace JFolderCollection.Models
{
    /// <summary>
    /// Resultado consolidado do processamento de criação e atualização de coleções.
    /// </summary>
    public class CollectionSyncResult
    {
        /// <summary>
        /// Obtém ou define a mensagem resumo exibida ao usuário.
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// Obtém ou define a quantidade de novas coleções criadas.
        /// </summary>
        public int Created { get; set; }

        /// <summary>
        /// Obtém ou define a quantidade de coleções existentes atualizadas.
        /// </summary>
        public int Updated { get; set; }

        /// <summary>
        /// Obtém ou define a quantidade de pastas ignoradas porque a coleção já existia.
        /// </summary>
        public int Skipped { get; set; }

        /// <summary>
        /// Obtém ou define a quantidade de pastas ignoradas por não conterem filmes indexados no Jellyfin.
        /// </summary>
        public int Empty { get; set; }

        /// <summary>
        /// Obtém ou define o total de pastas de coleção avaliadas.
        /// </summary>
        public int Total { get; set; }
    }
}
