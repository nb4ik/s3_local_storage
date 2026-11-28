using Microsoft.Data.Sqlite;
using s3_storage.DB;

namespace s3_storage;

public record MoveResult(int Moved, List<long> Conflicts);

public partial class DataBase
{
    public static FileItem? GetFileForUser(long fileId, long userId)
    {
        const string sql = @"
            SELECT Files.FileName, Files.FileExtension, Files.StorageKey, Files.ContentType
            FROM Files INNER JOIN Folders ON Folders.Id = Files.FolderId
            WHERE Files.Id = @id AND Folders.UserId = @userId LIMIT 1;";

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", fileId);
        cmd.Parameters.AddWithValue("@userId", userId);

        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new FileItem
        {
            Id = fileId,
            FileName = r.GetString(0),
            FileExtension = r.GetString(1),
            StorageKey = r.GetString(2),
            ContentType = r.IsDBNull(3) ? null : r.GetString(3)
        };
    }

    public static long? AddFolder(long parentId, string name, long userId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        using (var check = new SqliteCommand(
            "SELECT 1 FROM Folders WHERE ParentId = @parentId AND UserId = @userId AND FolderName = @name LIMIT 1;",
            connection, transaction))
        {
            check.Parameters.AddWithValue("@parentId", parentId);
            check.Parameters.AddWithValue("@userId", userId);
            check.Parameters.AddWithValue("@name", name);
            if (check.ExecuteScalar() != null) return null;
        }

        using var insert = new SqliteCommand(
            "INSERT INTO Folders (FolderName, ParentId, UserId) VALUES (@name, @parentId, @userId); SELECT last_insert_rowid();",
            connection, transaction);
        insert.Parameters.AddWithValue("@name", name);
        insert.Parameters.AddWithValue("@parentId", parentId);
        insert.Parameters.AddWithValue("@userId", userId);
        long id = (long)insert.ExecuteScalar()!;

        transaction.Commit();
        return id;
    }

    public static MoveResult MoveFiles(IEnumerable<long> fileIds, long targetFolderId, long userId)
    {
        const string sql = @"
            UPDATE Files SET FolderId = @target
            WHERE Id = @id AND FolderId <> @target
              AND FolderId IN (SELECT Id FROM Folders WHERE UserId = @userId);";

        int moved = 0;
        var conflicts = new List<long>();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        foreach (long id in fileIds)
        {
            using var cmd = new SqliteCommand(sql, connection, transaction);
            cmd.Parameters.AddWithValue("@target", targetFolderId);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@userId", userId);
            try { moved += cmd.ExecuteNonQuery(); }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19) { conflicts.Add(id); } // UNIQUE
        }

        transaction.Commit();
        return new MoveResult(moved, conflicts);
    }

    public static List<string>? DeleteFolderTree(long folderId, long userId)
    {
        // ParentId IS NOT NULL: корневую папку пользователя удалить нельзя
        const string tree = @"
            WITH RECURSIVE Tree(Id) AS (
                SELECT Id FROM Folders
                WHERE Id = @folderId AND UserId = @userId AND ParentId IS NOT NULL
                UNION
                SELECT f.Id FROM Folders f
                INNER JOIN Tree t ON f.ParentId = t.Id
                WHERE f.UserId = @userId
            )";

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        SqliteCommand Cmd(string sql)
        {
            var c = new SqliteCommand(tree + sql, connection, transaction);
            c.Parameters.AddWithValue("@folderId", folderId);
            c.Parameters.AddWithValue("@userId", userId);
            return c;
        }

        var keys = new List<string>();
        using (var select = Cmd(" SELECT StorageKey FROM Files WHERE FolderId IN (SELECT Id FROM Tree);"))
        using (var reader = select.ExecuteReader())
        {
            while (reader.Read())
                keys.Add(reader.GetString(0));
        }

        using (var delFiles = Cmd(" DELETE FROM Files WHERE FolderId IN (SELECT Id FROM Tree);"))
            delFiles.ExecuteNonQuery();

        int deletedFolders;
        using (var delFolders = Cmd(" DELETE FROM Folders WHERE Id IN (SELECT Id FROM Tree);"))
            deletedFolders = delFolders.ExecuteNonQuery();

        if (deletedFolders == 0)
            return null;

        transaction.Commit();
        return keys;
    }
}