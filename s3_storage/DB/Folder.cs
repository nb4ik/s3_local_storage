namespace s3_storage.DB
{
    public class Folder
    {
        public long Id { get; set; }
        public string FolderName { get; set; } = string.Empty;
        public long? ParentId { get; set; }
        public long UserId { get; set; }
    }
}
