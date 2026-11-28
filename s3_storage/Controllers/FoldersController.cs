using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace s3_storage.Controllers;

[ApiController]
[Route("api/folders")]
[Authorize]
public class FoldersController : ControllerBase
{
    private readonly S3_Client _s3;
    private readonly ILogger<FoldersController> _logger;

    public FoldersController(S3_Client s3, ILogger<FoldersController> logger)
    {
        _s3 = s3;
        _logger = logger;
    }

    // DELETE /api/folders/5
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id)
    {
        if (!long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out long userId))
            return Unauthorized();

        List<string>? storageKeys = DataBase.DeleteFolderTree(id, userId);

        if (storageKeys is null)
            return NotFound("Папка не найдена, либо это корневая папка (её удалять нельзя).");

        try
        {
            await _s3.DeleteManyAsync(storageKeys);
        }
        catch (Exception ex)
        {

            _logger.LogError(ex,
                "Папка {FolderId} удалена из БД, но удалить объекты из MinIO не удалось ({Count} шт.)",
                id, storageKeys.Count);
        }

        return NoContent(); // 204: успех, тела ответа нет
    }
}