using System.Security.Claims;
using System.Text;
using Auth.API.DTOs;
using Auth.API.DTOs.Response;
using Auth.API.Services.Interfaces;
using Auth.Data.Data;
using Auth.Data.Data.Models;
using AutoMapper;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using static BCrypt.Net.BCrypt;

namespace Auth.API.Services.Classes;

public class AccountService : IAccountService
{
    private readonly AuthDbContext _context;
    private readonly IMapper _mapper;
    private readonly IWebHostEnvironment _env;
    private readonly IEmailSender _emailSender;
    private readonly ITokenService _tokenService;

    public AccountService(AuthDbContext context, IMapper mapper, IWebHostEnvironment env, 
        ITokenService tokenService, IEmailSender emailSender)
    {
        _context = context;
        _mapper = mapper;
        _env = env;
        _tokenService = tokenService;
        _emailSender = emailSender;
    }

    public async Task VerifyEmailAsync(string id)
    {
        var user = await _context.Users.FindAsync(id);
        user.IsConfirmed = true;
        await _context.SaveChangesAsync();
    }

    public async Task<Result> ConfirmEmailAsync(HttpContext context, ClaimsPrincipal userPrincipal, string token)
    {
        var email = userPrincipal.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;
        var username = userPrincipal.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value;
        
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(username))
            return Result.Error("Не удалось получить информацию о пользователе");
            
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user == null)
            return Result.Error("Пользователь не найден");

        var filePath = Path.Combine(_env.ContentRootPath, "wwwroot", "EmailConfirmation.html");
        if (!File.Exists(filePath))
            return Result.Error("Файл подтверждения не найден");

        var emailContent = await File.ReadAllTextAsync(filePath);
        var confirmationLink = $"{context.Request.Scheme}://{context.Request.Host}/api/Account/Email/Verify/{user.Id}/{token}";
        
        var message = emailContent
            .Replace("{Username}", username)
            .Replace("{ConfirmationLink}", confirmationLink);

        await _emailSender.SendEmailAsync(email, "Подтверждение email", message);

        return Result.Success("Письмо с подтверждением отправлено");
    }


    public async Task<Result> RegisterAsync(RegisterRequestDTO request)
    {
        // Используем транзакцию для обеспечения атомарности операций
        using var transaction = await _context.Database.BeginTransactionAsync();
        
        try
        {
            // Проверяем, существует ли пользователь с таким email
            var existingUser = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email == request.Email);
                
            if (existingUser != null)
                return Result.Error("Пользователь с таким email уже существует");

            // Проверяем, существует ли пользователь с таким именем пользователя
            var existingUsername = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Username == request.Username);
                
            if (existingUsername != null)
                return Result.Error("Пользователь с таким именем уже существует");

            // Валидация пароля до маппинга
            var passwordPattern = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$";
            if (request.Password != request.ConfirmPassword)
                return Result.Error("Пароли не совпадают");
            if (!System.Text.RegularExpressions.Regex.IsMatch(request.Password, passwordPattern))
                return Result.Error("Пароль должен быть не менее 8 символов, содержать строчные и прописные буквы и цифру");
            
            // Маппинг DTO в сущность User
            var user = _mapper.Map<User>(request);
            
            // Хешируем пароль
            user.Password = HashPassword(user.Password);
            user.IsConfirmed = true; // Автоматически подтверждаем email
            user.CreatedAt = DateTime.UtcNow;

            // Находим или создаем роль пользователя по умолчанию
            // Используем FirstOrDefaultAsync с AsNoTracking для оптимизации
            var defaultRole = await _context.Roles
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Name == "User");
                
            if (defaultRole == null)
            {
                // Создаем роль, если она не существует
                defaultRole = new Role { 
                    Id = Guid.NewGuid().ToString(),
                    Name = "User",
                    CreatedAt = DateTime.UtcNow
                };
                
                _context.Roles.Add(defaultRole);
                await _context.SaveChangesAsync();
                
                // Отслеживаем сущность после сохранения
                _context.Entry(defaultRole).State = EntityState.Detached;
            }

            // Добавляем пользователя
            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            // Назначаем роль пользователю
            var userRole = new UserRole
            {
                UserId = user.Id,
                RoleId = defaultRole.Id,
                CreatedAt = DateTime.UtcNow
            };
            
            _context.UserRoles.Add(userRole);
            await _context.SaveChangesAsync();

            // Фиксируем транзакцию
            await transaction.CommitAsync();

            // Логируем результат регистрации и входные данные
            Console.WriteLine($"Регистрация пользователя: Email={request.Email}, Username={request.Username}");
            Console.WriteLine($"Результат: Пользователь успешно зарегистрирован и авторизован.");
            return Result.Success("Пользователь успешно зарегистрирован и авторизован.");
        }
        catch (DbUpdateException dbEx)
        {
            // Откатываем транзакцию в случае ошибки
            await transaction.RollbackAsync();
            
            // Логируем детали ошибки
            Console.WriteLine($"Database error during registration: {dbEx.InnerException?.Message ?? dbEx.Message}");
            
            // Возвращаем более информативное сообщение об ошибке
            return Result.Error("Произошла ошибка при сохранении данных. Пожалуйста, попробуйте еще раз.");
        }
        catch (Exception ex)
        {
            // Откатываем транзакцию в случае ошибки
            await transaction.RollbackAsync();
            
            // Логируем ошибку
            Console.WriteLine($"Error during registration: {ex}");
            
            // Возвращаем общее сообщение об ошибке
            return Result.Error($"Ошибка при регистрации пользователя: {ex.Message}");
        }
    }

    public async Task<string> GetIdByEmailAsync(string email)
    {
        return await _context.Users
            .Where(u => u.Email == email)
            .Select(u => u.Id)
            .FirstOrDefaultAsync();
    }
}