using Microsoft.Data.Sqlite;
using s3_storage.DB;
using System.Globalization;

namespace s3_storage
{
    public partial class DataBase
    {
        public static Folder? GetRootFolder(long userId)
        {
            const string sql = @"SELECT Id, FolderName, ParentId, UserId FROM Folders 
            WHERE UserId = @userId AND ParentId IS NULL LIMIT 1;";

            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var cmd = new SqliteCommand(sql, connection);
            cmd.Parameters.AddWithValue("@userId", userId);

            using var reader = cmd.ExecuteReader();
            return reader.Read() ? ReadFolder(reader) : null;
        }

        public static Folder? GetFolder(long folderId, long userId)
        {
            const string sql = @"SELECT Id, FolderName, ParentId, UserId FROM Folders 
            WHERE Id = @folderId AND UserId = @userId LIMIT 1;";

            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var cmd = new SqliteCommand(sql, connection);
            cmd.Parameters.AddWithValue("@folderId", folderId);
            cmd.Parameters.AddWithValue("@userId", userId);

            using var reader = cmd.ExecuteReader();
            return reader.Read() ? ReadFolder(reader) : null;
        }

        public static List<Folder> GetSubfolders(long folderId, long userId)
        {
            const string sql = @"
            SELECT Id, FolderName, ParentId, UserId FROM Folders
            WHERE ParentId = @folderId AND UserId = @userId
            ORDER BY FolderName COLLATE NOCASE;";

            var folders = new List<Folder>();

            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var cmd = new SqliteCommand(sql, connection);
            cmd.Parameters.AddWithValue("@folderId", folderId);
            cmd.Parameters.AddWithValue("@userId", userId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                folders.Add(ReadFolder(reader));

            return folders;
        }

        public static List<FileItem> GetFiles(long folderId, long userId)
        {
            const string sql = @"SELECT Files.Id, Files.FileName, Files.FileExtension, Files.FileSize, 
                Files.ContentType, Files.CreatedAt 
            FROM Files 
            INNER JOIN Folders ON Folders.Id = Files.FolderId 
            WHERE Files.FolderId = @folderId AND Folders.UserId = @userId 
            ORDER BY Files.FileName COLLATE NOCASE, Files.FileExtension;";

            var files = new List<FileItem>();

            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var cmd = new SqliteCommand(sql, connection);
            cmd.Parameters.AddWithValue("@folderId", folderId);
            cmd.Parameters.AddWithValue("@userId", userId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                files.Add(new FileItem
                {
                    Id = reader.GetInt64(0),
                    FileName = reader.GetString(1),
                    FileExtension = reader.GetString(2),
                    FileSize = reader.GetInt64(3),
                    FolderId = folderId,
                    ContentType = reader.IsDBNull(4) ? null : reader.GetString(4),
                    CreatedAt = DateTime.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                });
            }
            return files;
        }

        private static Folder ReadFolder(SqliteDataReader reader) => new()
        {
            Id = reader.GetInt64(0),
            FolderName = reader.GetString(1),
            ParentId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
            UserId = reader.GetInt64(3)
        };
    }
}
