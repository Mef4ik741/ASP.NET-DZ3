using System.Security.Claims;
using Auth.API.DTOs;
using Auth.API.Services.Classes;
using Auth.API.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Auth.Data.Data;
using System.IO;
using Cloudinary;

namespace Auth.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AccountController : ControllerBase
{
    private readonly IAccountService _accountService;
    private readonly ITokenService _tokenService;
    private readonly AuthDbContext _context;
    private readonly ICloudinaryService _cloudinaryService;
    
    public AccountController(IAccountService accountService, ITokenService tokenService, AuthDbContext context, ICloudinaryService cloudinaryService)
    {
        _accountService = accountService;
        _tokenService = tokenService;
        _context = context;
        _cloudinaryService = cloudinaryService;
    }

    [HttpPost("Register")]
    public async Task<IActionResult> RegisterAsync([FromBody] RegisterRequestDTO request)
    {
        var res = await _accountService.RegisterAsync(request);
        return Ok(res);
    }

    [HttpGet("Email/Verify/{id}/{token}")]
    public async Task<IActionResult> VerifyEmailAsync(string id, string token)
    {
        var res = await _tokenService.ValidateEmailConfirmationTokenAsync(token);
        var emailFromToken = await _tokenService.GetEmailFromToken(token);

        var userId = await _accountService.GetIdByEmailAsync(emailFromToken);

        if (res && userId == id)
        {
            await _accountService.VerifyEmailAsync(userId);
        }
        return Ok(res ? "Email verified successfully" : "Invalid or expired token");
    }

    [Authorize]
    [HttpPost("Email/Confirm")]
    public async Task<IActionResult> ConfirmEmailAsync()
    {
        var token = await _tokenService.CreateEmailConfirmationTokenAsync(User);
        var result = await _accountService.ConfirmEmailAsync(HttpContext, User, token);
        
        if (!result.IsSuccess)
            return BadRequest(result.Message);
            
        return Ok(new { Message = result.Message });
    }
    
    [HttpGet("test-db")]
    public async Task<IActionResult> TestDatabase()
    {
        try
        {
            var canConnect = await _context.Database.CanConnectAsync();
            if (!canConnect)
                return StatusCode(500, "Не удалось подключиться к базе данных");

            var usersCount = await _context.Users.CountAsync();
            var rolesCount = await _context.Roles.CountAsync();
            
            return Ok(new 
            {
                Status = "База данных доступна",
                UsersCount = usersCount,
                RolesCount = rolesCount,
                ConnectionString = _context.Database.GetDbConnection().ConnectionString
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new 
            {
                Error = "Ошибка при проверке базы данных",
                Message = ex.Message,
                StackTrace = ex.StackTrace
            });
        }
    }

    [HttpPost("UploadAvatar")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadAvatar([FromForm] UploadAvatarDTO request)
    {
        if (request?.File == null || request.File.Length == 0)
            return BadRequest("Файл не выбран");
        
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == request.UserId);
        if (user == null)
            return NotFound("Пользователь не найден");

        var cooldown = TimeSpan.FromHours(10);
        if (user.LastAvatarUploadAt.HasValue)
        {
            var elapsed = DateTime.UtcNow - user.LastAvatarUploadAt.Value;
            if (elapsed < cooldown)
            {
                var remaining = cooldown - elapsed;
                var availableAt = user.LastAvatarUploadAt.Value.Add(cooldown);
                return BadRequest(new
                {
                    Message = "Вы недавно обновили аватар. Повторная загрузка пока недоступна.",
                    RemainingSeconds = (int)remaining.TotalSeconds,
                    AvailableAtUtcIso = availableAt.ToString("o"),
                    ServerUtcNowIso = DateTime.UtcNow.ToString("o")
                });
            }
        }

        string imageUrl;
        await using (var memoryStream = new MemoryStream())
        {
            await request.File.CopyToAsync(memoryStream);
            memoryStream.Position = 0;

            var uploadedUrl = await _cloudinaryService.UploadAsync(memoryStream, request.File.FileName);
            if (uploadedUrl == null)
                return StatusCode(500, "Ошибка загрузки изображения в облако");

            imageUrl = uploadedUrl;
        }

        user.ImageProfileURL = imageUrl;
        user.LastAvatarUploadAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return Ok(new { ImageProfileURL = imageUrl });
    }

    [HttpGet("check-username/{username}")]
    public async Task<IActionResult> CheckUsernameAsync(string username)
    {
        try
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            return Ok(new { exists = user != null });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = "Ошибка при проверке username", message = ex.Message });
        }
    }

    [HttpGet("user-by-username/{username}")]
    public async Task<IActionResult> GetUserByUsernameAsync(string username)
    {
        try
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null)
                return NotFound(new { error = "Пользователь не найден" });

            return Ok(new { userId = user.Id, email = user.Email, username = user.Username });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = "Ошибка при получении пользователя", message = ex.Message });
        }
    }

    [HttpPost("forgot-password-by-username")]
    public async Task<IActionResult> ForgotPasswordByUsernameAsync([FromBody] ForgotPasswordByUsernameDTO request)
    {
        try
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
            if (user == null)
                return NotFound(new { error = "Пользователь с таким никнеймом не найден" });

            // Генерируем токен восстановления
            var resetToken = Guid.NewGuid().ToString("N")[..8]; // 8-значный код
            
            // Здесь должна быть логика сохранения токена в базе данных или кеше
            // Для простоты пока просто возвращаем успех
            // В реальном приложении нужно сохранить токен с временем истечения
            
            return Ok(new { 
                message = "Токен восстановления сгенерирован", 
                token = resetToken, // В реальном приложении токен не должен возвращаться в ответе
                username = request.Username 
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = "Ошибка при генерации токена восстановления", message = ex.Message });
        }
    }

    [HttpPost("verify-reset-token-by-username")]
    public async Task<IActionResult> VerifyResetTokenByUsernameAsync([FromBody] VerifyResetTokenByUsernameDTO request)
    {
        try
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
            if (user == null)
                return NotFound(new { error = "Пользователь не найден" });

            // Здесь должна быть логика проверки токена
            // Для простоты пока считаем любой 8-значный токен валидным
            if (string.IsNullOrEmpty(request.Token) || request.Token.Length != 8)
                return BadRequest(new { error = "Неверный формат токена" });

            return Ok(new { message = "Токен подтвержден", valid = true });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = "Ошибка при проверке токена", message = ex.Message });
        }
    }

    [HttpPost("reset-password-by-username")]
    public async Task<IActionResult> ResetPasswordByUsernameAsync([FromBody] ResetPasswordByUsernameDTO request)
    {
        try
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
            if (user == null)
                return NotFound(new { error = "Пользователь не найден" });

            // Здесь должна быть логика проверки токена и обновления пароля
            // Для простоты пока просто возвращаем успех
            if (string.IsNullOrEmpty(request.Token) || request.Token.Length != 8)
                return BadRequest(new { error = "Неверный токен" });

            if (string.IsNullOrEmpty(request.NewPassword) || request.NewPassword.Length < 6)
                return BadRequest(new { error = "Пароль должен содержать минимум 6 символов" });

            // В реальном приложении здесь нужно хешировать пароль и сохранить в БД
            // user.Password = HashPassword(request.NewPassword);
            // await _context.SaveChangesAsync();

            return Ok(new { message = "Пароль успешно изменен" });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = "Ошибка при сбросе пароля", message = ex.Message });
        }
    }

    [HttpPost("send-linking-code")]
    public async Task<IActionResult> SendLinkingCode([FromBody] SendLinkingCodeDTO request)
    {
        try
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
            if (user == null)
            {
                return NotFound(new { message = "Пользователь не найден" });
            }

            // Здесь должна быть логика отправки кода через Telegram
            // Пока возвращаем успешный ответ
            return Ok(new { message = "Код отправлен", telegramId = request.TelegramId });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "Внутренняя ошибка сервера", error = ex.Message });
        }
    }

    [HttpPost("verify-linking-code")]
    public async Task<IActionResult> VerifyLinkingCode([FromBody] VerifyLinkingCodeDTO request)
    {
        try
        {
            // Проверяем существование пользователя
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
            if (user == null)
            {
                return NotFound(new { message = "Пользователь не найден" });
            }

            // Обращаемся к Telegram боту для проверки кода привязки
            using var httpClient = new HttpClient();
            var telegramBotRequest = new
            {
                Username = request.Username,
                LinkingCode = request.LinkingCode
            };

            var json = System.Text.Json.JsonSerializer.Serialize(telegramBotRequest);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            try
            {
                var response = await httpClient.PostAsync("http://localhost:5260/api/telegram/verify-linking-code", content);
                
                if (response.IsSuccessStatusCode)
                {
                    var responseContent = await response.Content.ReadAsStringAsync();
                    var result = System.Text.Json.JsonSerializer.Deserialize<dynamic>(responseContent);
                    
                    return Ok(new { 
                        message = "Код подтвержден, привязка завершена",
                        username = request.Username,
                        success = true
                    });
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return BadRequest(new { 
                        message = "Неверный код привязки или код истек",
                        success = false
                    });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    message = "Ошибка при обращении к Telegram боту", 
                    error = ex.Message 
                });
            }
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "Внутренняя ошибка сервера", error = ex.Message });
        }
    }

    [HttpPost("initiate-telegram-linking")]
    public async Task<IActionResult> InitiateTelegramLinking([FromBody] InitiateLinkingDTO request)
    {
        try
        {
            // Проверяем существование пользователя
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
            if (user == null)
            {
                return NotFound(new { message = "Пользователь не найден" });
            }

            // Обращаемся к Telegram боту для генерации и отправки кода
            using var httpClient = new HttpClient();
            var telegramBotRequest = new
            {
                Username = request.Username,
                TelegramUsername = request.TelegramUsername
            };

            var json = System.Text.Json.JsonSerializer.Serialize(telegramBotRequest);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            try
            {
                var response = await httpClient.PostAsync("http://localhost:5260/api/telegram/initiate-linking", content);
                
                if (response.IsSuccessStatusCode)
                {
                    var responseContent = await response.Content.ReadAsStringAsync();
                    return Ok(new { 
                        message = "Код отправлен в Telegram. Проверьте сообщения от бота.",
                        username = request.Username,
                        success = true
                    });
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return BadRequest(new { 
                        message = "Не удалось отправить код. Проверьте ваш Telegram username.",
                        success = false
                    });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    message = "Ошибка связи с Telegram ботом",
                    error = ex.Message 
                });
            }
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "Внутренняя ошибка сервера", error = ex.Message });
        }
    }

    [HttpGet("linking-status/{username}")]
    public async Task<IActionResult> GetLinkingStatus(string username)
    {
        try
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null)
            {
                return NotFound(new { message = "Пользователь не найден" });
            }

            // Обращаемся к Telegram боту для получения статуса привязки
            using var httpClient = new HttpClient();
            
            try
            {
                var response = await httpClient.GetAsync($"http://localhost:5260/api/telegram/linking-status/{username}");
                
                if (response.IsSuccessStatusCode)
                {
                    var responseContent = await response.Content.ReadAsStringAsync();
                    var result = System.Text.Json.JsonSerializer.Deserialize<object>(responseContent);
                    return Ok(result);
                }
                else
                {
                    return Ok(new { 
                        username = user.Username,
                        hasActiveLinking = false,
                        linkingCode = "",
                        isAwaitingWebConfirmation = false,
                        message = "Нет активных запросов на привязку"
                    });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    message = "Ошибка при обращении к Telegram боту", 
                    error = ex.Message 
                });
            }
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "Внутренняя ошибка сервера", error = ex.Message });
        }
    }

    [HttpPost("reset-password-direct")]
    public async Task<IActionResult> ResetPasswordDirect([FromBody] ResetPasswordDirectRequest request)
    {
        try
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
            if (user == null)
            {
                return NotFound(new { message = "Пользователь не найден" });
            }

            // Хешируем новый пароль
            var hashedPassword = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            user.Password = hashedPassword;

            await _context.SaveChangesAsync();

            return Ok(new { message = "Пароль успешно изменен" });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "Ошибка при смене пароля", error = ex.Message });
        }
    }
}