namespace s3_storage.DB
{
    public class FileItem
    {
        public int Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string FileExtension { get; set; } = string.Empty;
        public long FileSize { get; set; }
        public long FolderId { get; set; }
    }
}
