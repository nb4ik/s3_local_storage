namespace s3_storage.DB
{
    public class FileItem
    {
        public long Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string FileExtension { get; set; } = string.Empty;
        public long FileSize { get; set; }
        public long FolderId { get; set; }
        public string StorageKey { get; set; } = string.Empty;     // ключ объекта в MinIO: "{userId}/{guid}"
        public string? ContentType { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
