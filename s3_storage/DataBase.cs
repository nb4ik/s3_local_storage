using Microsoft.Data.Sqlite;
using System.Security.Cryptography;

namespace s3_storage
{
    public class DataBase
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
                        FOREIGN KEY (FolderId) REFERENCES Folders(Id)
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
    }
}
