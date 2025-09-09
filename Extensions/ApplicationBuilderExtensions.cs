using Scalar.AspNetCore;
using Microsoft.Extensions.FileProviders;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Auth.Data.Data;
using Auth.Data.Data.Models;

namespace Auth.API.Extensions;

public static class ApplicationBuilderExtensions
{
    public static WebApplication UseApplicationMiddleware(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            // Swagger UI по адресу /swagger
            app.UseSwagger();
            app.UseSwaggerUI(c =>
            {
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "Auth API v1");
                c.RoutePrefix = "swagger"; // открывать по /swagger
            });

            // Также доступен OpenAPI документ по /openapi/v1.json
            app.MapOpenApi();
        }

        // HTTPS redirection should be first
        app.UseHttpsRedirection();
        
        // Add request logging for debugging
        app.Use(async (context, next) =>
        {
            Console.WriteLine($"🌐 [REQUEST] {context.Request.Method} {context.Request.Path}");
            Console.WriteLine($"🌐 [HEADERS] Authorization: {context.Request.Headers.Authorization}");
            Console.WriteLine($"🌐 [HOST] {context.Request.Host}");
            await next();
            Console.WriteLine($"🌐 [RESPONSE] {context.Response.StatusCode}");
        });

        // Configure CORS
        app.UseCors("AllowFrontend");
        
        // Configure static files and SPA fallback
        app.UseStaticFiles();
        
        // Serve static files from wwwroot
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(
                Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")),
            RequestPath = ""
        });

        // Enable routing
        app.UseRouting();
        
        // Authentication & Authorization
        app.UseAuthentication();
        app.UseAuthorization();
        
        // Seed default admin user and role (Approach B: Users table + UserRoles.UserId)
        try
        {
            SeedAdminUserAsync(app).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SEED][ERROR] Failed to seed admin user: {ex.Message}");
        }

        // Map controllers
        app.MapControllers();
        
        // SPA fallback
        app.MapFallbackToFile("index.html");
        
        // API documentation
        app.MapScalarApiReference();

        return app;
    }

    private static async Task SeedAdminUserAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AuthDbContext>();

        // Ensure database is created/migrated if your app uses migrations externally
        // await ctx.Database.MigrateAsync(); // uncomment if you want automatic migrations

        // 1) Ensure AppAdmin role exists
        var appAdminRole = await ctx.Roles.FirstOrDefaultAsync(r => r.Name == "AppAdmin");
        if (appAdminRole == null)
        {
            appAdminRole = new Role
            {
                Id = Guid.NewGuid().ToString(),
                Name = "AppAdmin",
                CreatedAt = DateTime.UtcNow
            };
            ctx.Roles.Add(appAdminRole);
            await ctx.SaveChangesAsync();
            Console.WriteLine("[SEED] Created role 'AppAdmin'");
        }

        // 2) Ensure admin user exists in Users
        var user = await ctx.Users.FirstOrDefaultAsync(u => u.Username == "admin");
        if (user == null)
        {
            user = new User
            {
                Id = Guid.NewGuid().ToString(),
                Name = "Test",
                Surname = "Admin",
                Username = "admin",
                Email = "admin@test.com",
                Password = BCrypt.Net.BCrypt.HashPassword("admin"),
                CreatedAt = DateTime.UtcNow
            };
            ctx.Users.Add(user);
            await ctx.SaveChangesAsync();
            Console.WriteLine("[SEED] Created user 'admin' with default password");
        }

        // 3) Ensure mapping via UserRoles with UserId
        var hasRole = await ctx.UserRoles.AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == appAdminRole.Id);
        if (!hasRole)
        {
            ctx.UserRoles.Add(new UserRole
            {
                UserId = user.Id,
                RoleId = appAdminRole.Id,
                CreatedAt = DateTime.UtcNow
            });
            await ctx.SaveChangesAsync();
            Console.WriteLine("[SEED] Assigned 'AppAdmin' role to user 'admin'");
        }
    }
}