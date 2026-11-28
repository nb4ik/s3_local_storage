using System.Net;
using System.Security.Claims;
using Amazon.S3;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace s3_storage.Controllers;

public record CreateFolderRequest(long ParentId, string Name);
public record MoveFilesRequest(List<long> FileIds, long TargetFolderId);

[ApiController]
[Authorize]
public class ExplorerController : ControllerBase
{
    private readonly S3_Client _s3;
    private readonly ILogger<ExplorerController> _logger;

    public ExplorerController(S3_Client s3, ILogger<ExplorerController> logger)
    {
        _s3 = s3;
        _logger = logger;
    }

    private bool TryGetUserId(out long userId) =>
        long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

    // GET /api/files/5: скачать файл
    [HttpGet("/api/files/{id:long}")]
    public async Task<IActionResult> Download(long id, CancellationToken ct)
    {
        if (!TryGetUserId(out long userId)) return Unauthorized();

        var file = DataBase.GetFileForUser(id, userId);
        if (file is null) return NotFound("Файл не найден.");

        try
        {
            var obj = await _s3.GetAsync(file.StorageKey, ct);
            Response.RegisterForDispose(obj); // закрыть ответ MinIO, когда отправка закончится
            Response.ContentLength = obj.ContentLength;
            Response.Headers["X-Content-Type-Options"] = "nosniff";

            return File(obj.ResponseStream, file.ContentType ?? "application/octet-stream",
                file.FileName + file.FileExtension);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            _logger.LogError("Файл {Id} есть в БД, но объекта {Key} нет в MinIO", id, file.StorageKey);
            return NotFound("Содержимое файла не найдено в хранилище.");
        }
    }

    // POST /api/files/move  { fileIds: [1,2], targetFolderId: 7 }
    [HttpPost("/api/files/move")]
    public IActionResult Move(MoveFilesRequest request)
    {
        if (!TryGetUserId(out long userId)) return Unauthorized();

        var ids = request.FileIds.Distinct().ToList();
        if (ids.Count == 0 || ids.Count > 1000)
            return BadRequest("Выберите от 1 до 1000 файлов.");

        if (!DataBase.FolderBelongsToUser(request.TargetFolderId, userId))
            return NotFound("Папка назначения не найдена.");

        var result = DataBase.MoveFiles(ids, request.TargetFolderId, userId);
        int skipped = ids.Count - result.Moved - result.Conflicts.Count;
        return Ok(new { moved = result.Moved, conflicts = result.Conflicts, skipped });
    }

    // POST /api/folders  { parentId: 5, name: "Документы" }
    [HttpPost("/api/folders")]
    public IActionResult CreateFolder(CreateFolderRequest request)
    {
        if (!TryGetUserId(out long userId)) return Unauthorized();

        string name = request.Name.Trim();
        if (name.Length is 0 or > 255 || name.Any(char.IsControl))
            return BadRequest("Некорректное имя папки.");

        if (!DataBase.FolderBelongsToUser(request.ParentId, userId))
            return NotFound("Родительская папка не найдена.");

        long? id = DataBase.AddFolder(request.ParentId, name, userId);
        return id is null ? Conflict("Папка с таким именем уже существует.") : Ok(new { id, name });
    }
}