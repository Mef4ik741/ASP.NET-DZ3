using System.Threading.Tasks;
using Auth.API.Services.Classes;
using Auth.API.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace Auth.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReviewController : ControllerBase
{
    private readonly ReviewService _reviewService;
    public ReviewController(ReviewService reviewService)
    {
        _reviewService = reviewService;
    }

    // Установить/обновить рейтинг (0..5, шаг 0.5)
    [HttpPost("rate")]
    public async Task<IActionResult> Rate([FromBody] RateRequestDTO dto)
    {
        if (dto == null) return BadRequest("Пустой запрос");
        var ok = await _reviewService.RateAsync(dto.UserId, dto.ReviewerId, dto.Rating, dto.Comment);
        if (!ok) return BadRequest("Некорректные данные или пользователь не найден");
        return Ok("Оценка сохранена");
    }

    // Получить средний рейтинг и количество отзывов по пользователю
    [HttpGet("average/{userId}")]
    public async Task<ActionResult<RatingSummaryDTO>> GetAverage(string userId)
    {
        var (avg, count) = await _reviewService.GetAverageAsync(userId);
        return Ok(new RatingSummaryDTO(userId, avg, count));
    }
}
