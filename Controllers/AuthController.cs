using Auth.API.DTOs;
using Auth.API.Services.Interfaces;
using Auth.Data.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Auth.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("Login")]
    public async Task<IActionResult> LoginAsync([FromBody] LoginRequestDTO request)
    {
        var res = await _authService.LoginAsync(request);

        return Ok(res);
    }

    [HttpPost("LoginByUsername")]
    public async Task<IActionResult> LoginByUsernameAsync([FromBody] LoginByUsernameRequestDTO request)
    {
        var res = await _authService.LoginByUsernameAsync(request);

        return Ok(res);
    }

    [HttpGet("me")]
    [Authorize]
    public IActionResult GetMe()
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var username = User.FindFirst(ClaimTypes.Name)?.Value;
            var email = User.FindFirst(ClaimTypes.Email)?.Value;
            var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

            if (string.IsNullOrEmpty(userId))
                return Unauthorized("Пользователь не авторизован");

            return Ok(new 
            {
                UserId = userId,
                Username = username,
                Email = email,
                Roles = roles
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Внутренняя ошибка сервера: {ex.Message}");
        }
    }
}