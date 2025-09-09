using Auth.API.Controllers;
using Auth.API.Services.Interfaces;
using Auth.Data.Data;
using Auth.Data.Data.Models;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Auth.API.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Auth.API.Services.Classes;

public class AdminService : IAdminService
{
    private readonly AuthDbContext _context;
    private readonly IConfiguration _configuration;

    public AdminService(AuthDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<IActionResult> RegisterAdmin(AdminRegisterDto dto)
    {
        if (await _context.Admins.AnyAsync(a => a.Username == dto.Username))
            return new BadRequestObjectResult(new { message = "Username уже занят" });
        if (await _context.Admins.AnyAsync(a => a.Email == dto.Email))
            return new BadRequestObjectResult(new { message = "Email уже занят" });

        var admin = new Admins
        {
            Id = Guid.NewGuid().ToString(),
            Name = dto.Name,
            Surname = dto.Surname,
            Username = dto.Username,
            Email = dto.Email,
            Password = BCrypt.Net.BCrypt.HashPassword(dto.Password),
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };
        _context.Admins.Add(admin);
        await _context.SaveChangesAsync();
        return new OkObjectResult(new { message = "Админ успешно зарегистрирован!" });
    }

    public async Task<IActionResult> LoginAdmin(AdminLoginDto dto)
    {
        try
        {
            Console.WriteLine($"[DEBUG] LoginAdmin called with UsernameOrEmail: {dto.UsernameOrEmail}");
            
            var admin = await _context.Users
                .FirstOrDefaultAsync(u => u.Username == dto.UsernameOrEmail || u.Email == dto.UsernameOrEmail);

            if (admin == null)
            {
                Console.WriteLine("[DEBUG] Login failed: user not found");
                return new BadRequestObjectResult(new { message = "Неверные учетные данные" });
            }

            if (!BCrypt.Net.BCrypt.Verify(dto.Password, admin.Password))
            {
                Console.WriteLine("[DEBUG] Login failed: invalid password");
                return new BadRequestObjectResult(new { message = "Неверные учетные данные" });
            }

            var userRoles = await _context.UserRoles
                .Include(ur => ur.Role)
                .Where(ur => ur.UserId == admin.Id)
                .Select(ur => ur.Role.Name)
                .ToListAsync();

            Console.WriteLine($"[DEBUG] User roles: {string.Join(", ", userRoles)}");

            if (!userRoles.Contains("AppAdmin"))
            {
                Console.WriteLine("[DEBUG] Login failed: user does not have AppAdmin role");
                return new BadRequestObjectResult(new { message = "Недостаточно прав доступа" });
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, admin.Id),
                new Claim(ClaimTypes.Name, admin.Username),
                new Claim(ClaimTypes.Email, admin.Email),
                new Claim("AdminType", "Admin")
            };

            foreach (var role in userRoles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            Console.WriteLine($"[DEBUG] Claims created: {claims.Count}");
            Console.WriteLine($"[DEBUG] Roles in claims: {string.Join(", ", userRoles)}");

            var secret = _configuration["JWT:SecretKey"];
            if (string.IsNullOrWhiteSpace(secret))
            {
                throw new ArgumentNullException("JWT:SecretKey", "JWT SecretKey configuration is missing");
            }

            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
            var signingCred = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256Signature);

            var tokenLifetime = int.Parse(_configuration["JWT:TokenLifetimeMinutes"] ?? "60");
            var issuer = _configuration["JWT:ValidIssuer"];
            var audience = _configuration.GetSection("JWT:ValidAudience").Get<string[]>()?.FirstOrDefault();

            var securityToken = new JwtSecurityToken(
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(tokenLifetime),
                issuer: issuer,
                audience: audience,
                signingCredentials: signingCred);

            var tokenString = new JwtSecurityTokenHandler().WriteToken(securityToken);
            
            await _context.SaveChangesAsync();

            Console.WriteLine("[DEBUG] Login successful, token generated");

            return new OkObjectResult(
                new AdminLoginResponseDto(
                    tokenString,
                    new AdminInfoDto(
                        admin.Id,
                        admin.Name,
                        admin.Surname,
                        admin.Username,
                        admin.Email,
                        userRoles
                    )
                )
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[DEBUG] Login exception: {ex.Message}");
            return new ObjectResult(new
            {
                message = "Внутренняя ошибка сервера",
                error = ex.Message,
                stackTrace = ex.StackTrace
            })
            { StatusCode = 500 };
        }
    }
}