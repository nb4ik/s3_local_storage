using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using s3_storage.DB;

namespace s3_storage.Controllers;

public record FolderDto(long Id, string Name);
public record FileDto(long Id, string Name, long Size, string? ContentType, DateTime CreatedAt);
public record FolderContentsDto(
    long FolderId,
    string FolderName,
    long? ParentId, 
    List<FolderDto> Folders,
    List<FileDto> Files);

[ApiController]
[Route("api/nodes")]
[Authorize]
public class NodesController : ControllerBase
{
    // GET /api/nodes             -> содержимое корневой папки
    // GET /api/nodes?parentId=5  -> содержимое папки 5
    [HttpGet]
    public IActionResult List([FromQuery] long? parentId)
    {
        if (!long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long userId))
            return Unauthorized();

        Folder? current = parentId is null
            ? DataBase.GetRootFolder(userId)
            : DataBase.GetFolder(parentId.Value, userId);

        if (current is null)
            return NotFound("Папка не найдена.");

        var folders = DataBase.GetSubfolders(current.Id, userId)
            .Select(f => new FolderDto(f.Id, f.FolderName))
            .ToList();

        var files = DataBase.GetFiles(current.Id, userId)
            .Select(f => new FileDto(f.Id, f.FileName + f.FileExtension, f.FileSize, f.ContentType, f.CreatedAt))
            .ToList();

        return Ok(new FolderContentsDto(current.Id, current.FolderName, current.ParentId, folders, files));
    }
}