using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using s3_storage.DB;

namespace s3_storage.Controllers;

public record DeleteFilesRequest(List<long> FileIds);

[ApiController]
[Route("api/files")]
[Authorize]
public class FilesController : ControllerBase
{
    private const long MaxFileSize = 10L * 1024 * 1024 * 1024; // 10 ГБ

    private readonly S3_Client _s3;
    private readonly ILogger<FilesController> _logger;

    public FilesController(S3_Client s3, ILogger<FilesController> logger)
    {
        _s3 = s3;
        _logger = logger;
    }

    // POST /api/files  (multipart/form-data: file, folderId)
    [HttpPost]
    [RequestSizeLimit(MaxFileSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxFileSize)]
    public async Task<IActionResult> Upload(IFormFile file, [FromForm] long folderId, CancellationToken ct)
    {
        if (!long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long userId))
            return Unauthorized();

        if (file is null || file.Length == 0)
            return BadRequest("Файл не передан или пуст.");

        // Папка должна принадлежать текущему пользователю
        if (!DataBase.FolderBelongsToUser(folderId, userId))
            return NotFound("Папка не найдена.");

        // Имя из запроса используется только как метка в БД, а не как путь или ключ в S3
        string originalName = Path.GetFileName(file.FileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(originalName) || originalName.Length > 255)
            return BadRequest("Некорректное имя файла.");

        string name = Path.GetFileNameWithoutExtension(originalName);
        string ext = Path.GetExtension(originalName);
        if (name.Length == 0) // файлы вида ".gitignore"
        {
            name = ext;
            ext = string.Empty;
        }

        // Проверка до загрузки, чтобы не гонять большой файл зря
        if (DataBase.FileExistsInFolder(folderId, name, ext))
            return Conflict("Файл с таким именем уже есть в этой папке.");

        var item = new FileItem
        {
            FileName = name,
            FileExtension = ext,
            FileSize = file.Length,
            FolderId = folderId,
            StorageKey = $"{userId}/{Guid.NewGuid():N}",
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            CreatedAt = DateTime.UtcNow
        };

        // 1) содержимое в MinIO
        await using (var stream = file.OpenReadStream())
        {
            await _s3.UploadAsync(item.StorageKey, stream, item.ContentType, ct);
        }

        // 2) запись в БД; если не получилось, убираем объект из MinIO
        long? id;
        try
        {
            id = DataBase.AddFile(item);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось записать файл в БД, удаляю объект {Key}", item.StorageKey);
            await _s3.DeleteAsync(item.StorageKey, CancellationToken.None);
            throw;
        }

        if (id is null) // гонка: такое же имя появилось между проверкой и записью
        {
            await _s3.DeleteAsync(item.StorageKey, CancellationToken.None);
            return Conflict("Файл с таким именем уже есть в этой папке.");
        }

        return Ok(new { id, name = originalName, size = item.FileSize, folderId });
    }

    // DELETE /api/files/5
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id)
    {
        if (!long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long userId))
            return Unauthorized();

        string? storageKey = DataBase.DeleteFile(id, userId);

        if (storageKey is null)
            return NotFound("Файл не найден.");

        try
        {
            await _s3.DeleteAsync(storageKey, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Файл {FileId} удалён из БД, но удалить объект {Key} из MinIO не удалось",
                id, storageKey);
        }

        return Ok(new { deleted = 1 });
    }

    // POST /api/files/delete  или  DELETE /api/files/delete  { fileIds: [1, 2] }
    [HttpPost("delete")]
    [HttpDelete("delete")]
    public async Task<IActionResult> DeleteMany([FromBody] DeleteFilesRequest request)
    {
        if (!long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long userId))
            return Unauthorized();

        var ids = request.FileIds.Distinct().ToList();
        if (ids.Count == 0 || ids.Count > 1000)
            return BadRequest("Выберите от 1 до 1000 файлов.");

        List<string> storageKeys = DataBase.DeleteFiles(ids, userId);

        if (storageKeys.Count > 0)
        {
            try
            {
                await _s3.DeleteManyAsync(storageKeys);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Файлы удалены из БД, но удалить объекты из MinIO не удалось ({Count} шт.)",
                    storageKeys.Count);
            }
        }

        return Ok(new { deleted = storageKeys.Count });
    }
}
