using Auth.API.DTOs;
using Auth.API.Services.Interfaces;
using Auth.Data.Data.enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Auth.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BalanceController : ControllerBase
{
    private readonly IBalanceService _balanceService;

    public BalanceController(IBalanceService balanceService)
    {
        _balanceService = balanceService;
    }

    [HttpGet("my-balance")]
    public async Task<ActionResult<BalanceResponseDTO>> GetMyBalance()
    {
        try
        {
            // ВРЕМЕННОЕ ДИАГНОСТИЧЕСКОЕ ЛОГИРОВАНИЕ
            Console.WriteLine($"🔍 [BALANCE] User.Identity.IsAuthenticated: {User.Identity.IsAuthenticated}");
            Console.WriteLine($"🔍 [BALANCE] User.Claims count: {User.Claims.Count()}");
            
            foreach (var claim in User.Claims)
            {
                Console.WriteLine($"🔍 [BALANCE] Claim: {claim.Type} = {claim.Value}");
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            Console.WriteLine($"🔍 [BALANCE] Extracted userId: {userId}");
            
            if (string.IsNullOrEmpty(userId))
            {
                Console.WriteLine($"❌ [BALANCE] UserId is null or empty - returning Unauthorized");
                return Unauthorized("Пользователь не авторизован");
            }

            Console.WriteLine($"✅ [BALANCE] Calling _balanceService.GetUserBalanceAsync with userId: {userId}");
            var balance = await _balanceService.GetUserBalanceAsync(userId);
            Console.WriteLine($"✅ [BALANCE] Successfully got balance: {balance}");
            return Ok(balance);
        }
        catch (ArgumentException ex)
        {
            return NotFound(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Внутренняя ошибка сервера: {ex.Message}");
        }
    }

    [HttpPost("top-up")]
    public async Task<ActionResult<BalanceResponseDTO>> TopUpBalance([FromBody] TopUpBalanceRequestDTO request)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized("Пользователь не авторизован");

            if (request.Amount <= 0)
                return BadRequest("Сумма пополнения должна быть больше нуля");
                
            if (request.Amount < 30)
                return BadRequest("Минимальная сумма пополнения: 30 долларов");

            if (request.Amount > 100000)
                return BadRequest("Максимальная сумма пополнения: 100,000 долларов");

            var result = await _balanceService.TopUpBalanceAsync(userId, request);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Внутренняя ошибка сервера: {ex.Message}");
        }
    }

    [HttpPost("deduct")]
    public async Task<ActionResult<BalanceResponseDTO>> DeductBalance([FromBody] decimal amount, [FromQuery] string description = "Списание средств")
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized("Пользователь не авторизован");

            if (amount <= 0)
                return BadRequest("Сумма списания должна быть больше нуля");

            var result = await _balanceService.DeductBalanceAsync(userId, amount, description);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Внутренняя ошибка сервера: {ex.Message}");
        }
    }

    [HttpGet("transactions")]
    public async Task<ActionResult<TransactionHistoryResponseDTO>> GetTransactionHistory([FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized("Пользователь не авторизован");

            if (page < 1) page = 1;
            if (pageSize < 1 || pageSize > 100) pageSize = 10;

            var history = await _balanceService.GetTransactionHistoryAsync(userId, page, pageSize);
            return Ok(history);
        }
        catch (ArgumentException ex)
        {
            return NotFound(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Внутренняя ошибка сервера: {ex.Message}");
        }
    }

    [HttpGet("check-balance/{amount}")]
    public async Task<ActionResult<bool>> CheckSufficientBalance(decimal amount)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized("Пользователь не авторизован");

            var hasSufficientBalance = await _balanceService.HasSufficientBalanceAsync(userId, amount);
            return Ok(hasSufficientBalance);
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Внутренняя ошибка сервера: {ex.Message}");
        }
    }

    // Админские методы для управления балансом пользователей
    [HttpGet("user/{userId}")]
    [Authorize(Roles = "AppAdmin")]
    public async Task<ActionResult<BalanceResponseDTO>> GetUserBalance(string userId)
    {
        try
        {
            var balance = await _balanceService.GetUserBalanceAsync(userId);
            return Ok(balance);
        }
        catch (ArgumentException ex)
        {
            return NotFound(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Внутренняя ошибка сервера: {ex.Message}");
        }
    }

    [HttpPost("user/{userId}/process-payment")]
    [Authorize(Roles = "AppAdmin")]
    public async Task<ActionResult<BalanceResponseDTO>> ProcessUserPayment(string userId, [FromBody] ProcessPaymentRequestDTO request)
    {
        try
        {
            var result = await _balanceService.ProcessPaymentAsync(
                userId, 
                request.Amount, 
                request.Type, 
                request.Description, 
                request.PaymentMethod, 
                request.TransactionReference
            );
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Внутренняя ошибка сервера: {ex.Message}");
        }
    }
}

public class ProcessPaymentRequestDTO
{
    public decimal Amount { get; set; }
    public TransactionType Type { get; set; }
    public string Description { get; set; }
    public string? PaymentMethod { get; set; }
    public string? TransactionReference { get; set; }
}
