using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace s3_storage.Controllers;

public record AuthRequest(string Name, string Password);

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    [HttpPost("register")]
    public IActionResult Register(AuthRequest request)
    {
        string name = request.Name.Trim();

        if (name.Length is < 3 or > 50)
            return BadRequest("Имя должно быть от 3 до 50 символов.");

        if (request.Password.Length < 8)
            return BadRequest("Пароль должен быть не короче 8 символов.");

        return DataBase.AddUser(name, request.Password)
            ? Ok()
            : Conflict("Пользователь с таким именем уже существует.");
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(AuthRequest request)
    {
        var user = DataBase.GetUserByName(request.Name.Trim());

        if (user is null || !DataBase.VerifyHashedPassword(user.Password, request.Password))
            return Unauthorized("Неверное имя или пароль.");

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

        // rootFolderId нужен для загрузки файлов в корень хранилища
        return Ok(new { user.Name, rootFolderId = user.FolderId });
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Ok();
    }
}