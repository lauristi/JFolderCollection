namespace JFolderCollection.Models
{
    /// <summary>
    /// DTO para o corpo da requisição de criação e sincronização de coleções.
    /// </summary>
    public class CreateCollectionRequest
    {
        /// <summary>
        /// Obtém ou define o prefixo inicial a ser encontrado no nome da pasta.
        /// </summary>
        public string? CurrentPrefix { get; set; }

        /// <summary>
        /// Obtém ou define o texto que substituirá o prefixo inicial (pode ser vazio para removê-lo).
        /// </summary>
        public string? NewPrefix { get; set; }

        /// <summary>
        /// Obtém ou define o caminho físico do diretório raiz das pastas de coleções.
        /// </summary>
        public string? BaseFolderPath { get; set; }

        /// <summary>
        /// Obtém ou define o caminho físico do diretório contendo os posters das coleções.
        /// </summary>
        public string? PosterFolderPath { get; set; }

        /// <summary>
        /// Obtém ou define um valor indicando se todas as coleções existentes devem ser removidas antes do processamento.
        /// </summary>
        public bool DeleteAll { get; set; }

        /// <summary>
        /// Obtém ou define um valor indicando se apenas coleções ainda inexistentes devem ser criadas.
        /// </summary>
        public bool OnlyNew { get; set; } = true;
    }
}
