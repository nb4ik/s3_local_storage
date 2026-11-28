using Microsoft.Data.Sqlite;
using s3_storage.DB;
using System.Collections;
using System.Globalization;
using System.Security.Cryptography;

namespace s3_storage
{
    public partial class DataBase
    {
        private const string _connectionString = "Data Source=DB/database.db";
        public static void CreateDB()
        {
            using (var connection = new SqliteConnection(_connectionString))
            {
                connection.Open();

                string createTable = @"
                    CREATE TABLE IF NOT EXISTS Folders (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT, 
                        FolderName TEXT NOT NULL, 
                        ParentId INTEGER NULL, 
                        UserId INTEGER NULL, 
                        FOREIGN KEY (ParentId) REFERENCES Folders(Id),
                        FOREIGN KEY (UserId) REFERENCES Users(Id)
                        );

                    CREATE TABLE IF NOT EXISTS Files (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        FileName TEXT NOT NULL,
                        FileExtension TEXT NOT NULL,
                        FileSize INTEGER NOT NULL,
                        FolderId INTEGER NOT NULL,
                        StorageKey TEXT NOT NULL UNIQUE,
                        ContentType TEXT NULL,
                        CreatedAt TEXT NOT NULL,
                        FOREIGN KEY (FolderId) REFERENCES Folders(Id),
                        UNIQUE (FolderId, FileName, FileExtension)
                        );

                    CREATE TABLE IF NOT EXISTS Users (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,  
                        Name TEXT NOT NULL UNIQUE,
                        Password TEXT NOT NULL, 
                        FolderId INTEGER NULL, 
                        FOREIGN KEY (FolderId) REFERENCES Folders(Id)
                        );";

                using (var createCommand = new SqliteCommand(createTable, connection))
                {
                    createCommand.ExecuteNonQuery();
                }

            }
        }

        public static bool AddUser(string name, string password)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var transaction = connection.BeginTransaction();
            try
            {
                string hash = HashPassword(password);
                string folderName = $"{name}'s storage";

                string insertUser = @"
            INSERT INTO Users (Name, Password) 
            VALUES (@name, @password);
            SELECT last_insert_rowid();";

                long userId;
                using (var userCmd = new SqliteCommand(insertUser, connection, transaction))
                {
                    userCmd.Parameters.AddWithValue("@name", name);
                    userCmd.Parameters.AddWithValue("@password", hash);
                    userId = (long)userCmd.ExecuteScalar()!;
                }

                //создание корневой папки
                string insertFolder = @"
            INSERT INTO Folders (FolderName, ParentId, UserId) 
            VALUES (@folderName, NULL, @userId);
            SELECT last_insert_rowid();";

                long folderId;
                using (var folderCmd = new SqliteCommand(insertFolder, connection, transaction))
                {
                    folderCmd.Parameters.AddWithValue("@folderName", folderName);
                    folderCmd.Parameters.AddWithValue("@userId", userId);
                    folderId = (long)folderCmd.ExecuteScalar()!;
                }

                //привязка папки к пользователю
                string updateUser = "UPDATE Users SET FolderId = @folderId WHERE Id = @userId;";
                using (var updateCmd = new SqliteCommand(updateUser, connection, transaction))
                {
                    updateCmd.Parameters.AddWithValue("@folderId", folderId);
                    updateCmd.Parameters.AddWithValue("@userId", userId);
                    updateCmd.ExecuteNonQuery();
                }

                transaction.Commit();
                return true;
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19) //проверка на дубликат Name
            {
                transaction.Rollback();
                return false;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        public static bool FolderBelongsToUser(long folderId, long userId)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var cmd = new SqliteCommand(
                "SELECT 1 FROM Folders WHERE Id = @id AND UserId = @userId LIMIT 1;", connection);
            cmd.Parameters.AddWithValue("@id", folderId);
            cmd.Parameters.AddWithValue("@userId", userId);
            return cmd.ExecuteScalar() != null;
        }

        public static bool FileExistsInFolder(long folderId, string fileName, string fileExtension)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var cmd = new SqliteCommand(
                "SELECT 1 FROM Files WHERE FolderId = @folderId AND FileName = @name AND FileExtension = @ext LIMIT 1;",
                connection);
            cmd.Parameters.AddWithValue("@folderId", folderId);
            cmd.Parameters.AddWithValue("@name", fileName);
            cmd.Parameters.AddWithValue("@ext", fileExtension);
            return cmd.ExecuteScalar() != null;
        }

        //возвращает Id новой записи или null, если файл с таким именем в папке уже есть
        public static long? AddFile(FileItem file)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            const string sql = @"
                INSERT INTO Files (FileName, FileExtension, FileSize, FolderId, StorageKey, ContentType, CreatedAt)
                VALUES (@name, @ext, @size, @folderId, @key, @contentType, @createdAt);
                SELECT last_insert_rowid();";

            using var cmd = new SqliteCommand(sql, connection);
            cmd.Parameters.AddWithValue("@name", file.FileName);
            cmd.Parameters.AddWithValue("@ext", file.FileExtension);
            cmd.Parameters.AddWithValue("@size", file.FileSize);
            cmd.Parameters.AddWithValue("@folderId", file.FolderId);
            cmd.Parameters.AddWithValue("@key", file.StorageKey);
            cmd.Parameters.AddWithValue("@contentType", (object?)file.ContentType ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@createdAt", file.CreatedAt.ToString("o"));

            try
            {
                return (long)cmd.ExecuteScalar()!;
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19) //проверка существования файла
            {
                return null;
            }
        }

        public static Users? GetUserByName(string name)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var cmd = new SqliteCommand(
                "SELECT Id, Name, Password, FolderId FROM Users WHERE Name = @name LIMIT 1;", connection);
            cmd.Parameters.AddWithValue("@name", name);

            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
                return null;

            return new Users
            {
                Id = reader.GetInt64(0),
                Name = reader.GetString(1),
                Password = reader.GetString(2),
                FolderId = reader.IsDBNull(3) ? null : reader.GetInt64(3)
            };
        }

        public static void CreateFolder(string userId, string parentFolderId, string newFolderName)
        {
            if (string.IsNullOrWhiteSpace(newFolderName))
                throw new ArgumentException("Имя папки не может быть пустым.", nameof(newFolderName));

            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            string checkParent = "SELECT 1 FROM Folders WHERE Id = @parentId AND UserId = @userId LIMIT 1;";
            using (var checkCmd = new SqliteCommand(checkParent, connection))
            {
                checkCmd.Parameters.AddWithValue("@parentId", parentFolderId);
                checkCmd.Parameters.AddWithValue("@userId", userId);

                if (checkCmd.ExecuteScalar() == null)
                    throw new UnauthorizedAccessException("Родительская папка не найдена или принадлежит другому пользователю.");
            }

            string insertSql = @"
        INSERT INTO Folders (FolderName, ParentId, UserId) 
        VALUES (@folderName, @parentId, @userId);
        SELECT last_insert_rowid();";

            using var cmd = new SqliteCommand(insertSql, connection);
            cmd.Parameters.AddWithValue("@folderName", newFolderName);
            cmd.Parameters.AddWithValue("@parentId", parentFolderId);
            cmd.Parameters.AddWithValue("@userId", userId);
            cmd.ExecuteNonQuery();
        }

        public static (List<long> FolderIds, List<string> StorageKeys) GetFolderTree(long folderId, long userId)
        {
            var folderIds = new List<long>();
            var storageKeys = new List<string>();

            const string sql = @"
        WITH RECURSIVE Tree(Id) AS (
            SELECT Id FROM Folders WHERE Id = @folderId AND UserId = @userId
            UNION
            SELECT f.Id FROM Folders f
            INNER JOIN Tree t ON f.ParentId = t.Id
            WHERE f.UserId = @userId
        )
        SELECT Id AS FolderId, NULL AS StorageKey FROM Tree
        UNION ALL
        SELECT NULL, Files.StorageKey FROM Files
        WHERE Files.FolderId IN (SELECT Id FROM Tree);";

            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var cmd = new SqliteCommand(sql, connection);
            cmd.Parameters.AddWithValue("@folderId", folderId);
            cmd.Parameters.AddWithValue("@userId", userId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (!reader.IsDBNull(0))
                    folderIds.Add(reader.GetInt64(0));      // строка-папка
                else
                    storageKeys.Add(reader.GetString(1));   // строка-файл
            }

            return (folderIds, storageKeys);
        }

        public static string HashPassword(string password)
        {
            byte[] salt;
            byte[] buffer2;
            if (password == null)
            {
                throw new ArgumentNullException("password");
            }
            using (Rfc2898DeriveBytes bytes = new Rfc2898DeriveBytes(password, 0x10, 0x3e8))
            {
                salt = bytes.Salt;
                buffer2 = bytes.GetBytes(0x20);
            }
            byte[] dst = new byte[0x31];
            Buffer.BlockCopy(salt, 0, dst, 1, 0x10);
            Buffer.BlockCopy(buffer2, 0, dst, 0x11, 0x20);
            return Convert.ToBase64String(dst);
        }

        public static bool VerifyHashedPassword(string hashedPassword, string password)
        {
            byte[] buffer4;
            if (hashedPassword == null)
            {
                return false;
            }
            if (password == null)
            {
                throw new ArgumentNullException("password");
            }
            byte[] src = Convert.FromBase64String(hashedPassword);
            if ((src.Length != 0x31) || (src[0] != 0))
            {
                return false;
            }
            byte[] dst = new byte[0x10];
            Buffer.BlockCopy(src, 1, dst, 0, 0x10);
            byte[] buffer3 = new byte[0x20];
            Buffer.BlockCopy(src, 0x11, buffer3, 0, 0x20);
            using (Rfc2898DeriveBytes bytes = new Rfc2898DeriveBytes(password, dst, 0x3e8))
            {
                buffer4 = bytes.GetBytes(0x20);
            }
            return CryptographicOperations.FixedTimeEquals(buffer3, buffer4);
        }

        public static string? DeleteFile(long fileId, long userId)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var transaction = connection.BeginTransaction();
            try
            {
                const string selectSql = @"
                    SELECT f.StorageKey 
                    FROM Files f
                    INNER JOIN Folders fld ON f.FolderId = fld.Id
                    WHERE f.Id = @fileId AND fld.UserId = @userId
                    LIMIT 1;";

                string? storageKey;
                using (var selectCmd = new SqliteCommand(selectSql, connection, transaction))
                {
                    selectCmd.Parameters.AddWithValue("@fileId", fileId);
                    selectCmd.Parameters.AddWithValue("@userId", userId);
                    storageKey = selectCmd.ExecuteScalar() as string;
                }

                if (storageKey is null)
                {
                    transaction.Rollback();
                    return null;
                }

                const string deleteSql = "DELETE FROM Files WHERE Id = @fileId;";
                using (var deleteCmd = new SqliteCommand(deleteSql, connection, transaction))
                {
                    deleteCmd.Parameters.AddWithValue("@fileId", fileId);
                    deleteCmd.ExecuteNonQuery();
                }

                transaction.Commit();
                return storageKey;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        public static List<string> DeleteFiles(List<long> fileIds, long userId)
        {
            var storageKeys = new List<string>();
            if (fileIds.Count == 0)
                return storageKeys;

            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var transaction = connection.BeginTransaction();
            try
            {
                // Формируем параметры @id0, @id1... для безопасного IN (...)
                var paramNames = fileIds.Select((_, i) => $"@id{i}").ToList();
                string inClause = string.Join(", ", paramNames);

                string selectSql = $@"
                    SELECT f.Id, f.StorageKey
                    FROM Files f
                    INNER JOIN Folders fld ON f.FolderId = fld.Id
                    WHERE fld.UserId = @userId AND f.Id IN ({inClause});";

                var validIds = new List<long>();
                using (var selectCmd = new SqliteCommand(selectSql, connection, transaction))
                {
                    selectCmd.Parameters.AddWithValue("@userId", userId);
                    for (int i = 0; i < fileIds.Count; i++)
                        selectCmd.Parameters.AddWithValue(paramNames[i], fileIds[i]);

                    using var reader = selectCmd.ExecuteReader();
                    while (reader.Read())
                    {
                        validIds.Add(reader.GetInt64(0));
                        storageKeys.Add(reader.GetString(1));
                    }
                }

                if (validIds.Count > 0)
                {
                    var delParamNames = validIds.Select((_, i) => $"@delId{i}").ToList();
                    string deleteSql = $"DELETE FROM Files WHERE Id IN ({string.Join(", ", delParamNames)});";

                    using var deleteCmd = new SqliteCommand(deleteSql, connection, transaction);
                    for (int i = 0; i < validIds.Count; i++)
                        deleteCmd.Parameters.AddWithValue(delParamNames[i], validIds[i]);

                    deleteCmd.ExecuteNonQuery();
                }

                transaction.Commit();
                return storageKeys;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
    }
}