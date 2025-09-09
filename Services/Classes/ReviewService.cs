using System;
using System.Linq;
using System.Threading.Tasks;
using Auth.Data.Data;
using Auth.Data.Data.Models;
using Auth.Data.Data.enums;

using Microsoft.EntityFrameworkCore;

namespace Auth.API.Services.Classes;

public class ReviewService
{
    private readonly AuthDbContext _context;
    public ReviewService(AuthDbContext context)
    {
        _context = context;
    }

    // Установить/обновить звёздный рейтинг пользователю от конкретного рецензента
    public async Task<bool> RateAsync(string userId, string reviewerId, decimal rating, string? comment)
    {
        // Валидация рейтинга: 0..5, шаг 0.5
        if (rating < 0m || rating > 5m) return false;
        var step = (rating * 10) % 5; // 0.5 -> 5 при умножении на 10
        if (step != 0) return false;  // не кратно 0.5

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null) return false;

        // Сам себе оценку ставить нельзя
        if (userId == reviewerId) return false;

        var existing = await _context.Reviews
            .FirstOrDefaultAsync(r => r.UserId == userId && r.ReviewerId == reviewerId);

        if (existing == null)
        {
            _context.Reviews.Add(new Review
            {
                UserId = userId,
                ReviewerId = reviewerId,
                Rating = rating,
                Comment = comment
            });
        }
        else
        {
            existing.Rating = rating;
            existing.Comment = comment;
        }

        // Сохраняем оценку
        await _context.SaveChangesAsync();

        // Пересчёт агрегатов и ранга
        await RecalculateUserAggregatesAndRank(user);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<(decimal average, int count)> GetAverageAsync(string userId)
    {
        var query = _context.Reviews.AsNoTracking().Where(r => r.UserId == userId);
        var count = await query.CountAsync();
        if (count == 0) return (0m, 0);
        var avg = await query.AverageAsync(r => r.Rating);
        // Округление до 0.1
        avg = Math.Round(avg, 1, MidpointRounding.AwayFromZero);
        return (avg, count);
    }

    private async Task RecalculateUserAggregatesAndRank(User user)
    {
        var userId = user.Id;
        var reviews = _context.Reviews.Where(r => r.UserId == userId);
        var count = await reviews.CountAsync();
        var negative = await reviews.CountAsync(r => r.Rating < 3m);
        var avg = count == 0 ? 0m : await reviews.AverageAsync(r => r.Rating);

        user.ReviewCount = count;
        user.NegativeReviewCount = negative;

        UpdateRankByStars(user, avg, count);
    }
    
    private void UpdateRankByStars(User user, decimal avg, int count)
    {
        if (count >= 20 && avg <= 1.0m)
        {
            user.Rank = UserRank.Banned;
            return;
        }
        if (count >= 10 && avg < 2.0m)
        {
            user.Rank = UserRank.Fraudulent;
            return;
        }

        if (!user.IsVerified)
        {
            user.Rank = UserRank.Beginner;
            return;
        }

        if (count >= 1000 && avg >= 4.8m) { user.Rank = UserRank.Legendary; return; }
        if (count >= 700  && avg >= 4.7m) { user.Rank = UserRank.Ambassador; return; }
        if (count >= 400  && avg >= 4.6m) { user.Rank = UserRank.Veteran; return; }
        if (count >= 200  && avg >= 4.5m) { user.Rank = UserRank.Distinguished; return; }
        if (count >= 100  && avg >= 4.4m) { user.Rank = UserRank.Elite; return; }
        if (count >= 50   && avg >= 4.2m) { user.Rank = UserRank.Endorsed; return; }
        if (count >= 25   && avg >= 4.0m) { user.Rank = UserRank.Respected; return; }
        if (count >= 10   && avg >= 3.5m) { user.Rank = UserRank.Reliable; return; }
        if (count >= 3    && avg >= 3.0m) { user.Rank = UserRank.Trusted; return; }

        // Базовый
        user.Rank = UserRank.Verified;
    }
}
