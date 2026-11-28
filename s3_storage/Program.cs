using Microsoft.AspNetCore.Authentication.Cookies;

namespace s3_storage
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            Directory.CreateDirectory("DB");
            if (!File.Exists("DB/database.db"))
                DataBase.CreateDB();

            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddSingleton<S3_Client>();
            builder.Services.AddControllers();
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            builder.Services
                .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.Cookie.Name = "clouddrive.auth";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Strict;
                    options.ExpireTimeSpan = TimeSpan.FromDays(7);
                    options.SlidingExpiration = true;

                    // Для API отдаём коды вместо редиректа на страницу входа
                    options.Events.OnRedirectToLogin = ctx =>
                    {
                        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    };
                    options.Events.OnRedirectToAccessDenied = ctx =>
                    {
                        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return Task.CompletedTask;
                    };
                });
            builder.Services.AddAuthorization();

            builder.WebHost.ConfigureKestrel(options =>
            {
                options.Limits.MaxRequestBodySize = 10L * 1024 * 1024 * 1024;
            });

            var app = builder.Build();

            // Создаём бакет при старте
            await app.Services.GetRequiredService<S3_Client>().EnsureBucketExistsAsync();

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            // UseHttpsRedirection убран: в домашней сети работаем по HTTP

            app.UseDefaultFiles();
            app.UseStaticFiles();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllers();

            app.Run();
        }
    }
}