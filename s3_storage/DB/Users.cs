namespace s3_storage.DB
{
    public class Users
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public long? FolderId { get; set; } 
    }
}
