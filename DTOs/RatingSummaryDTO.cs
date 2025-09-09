namespace Auth.API.DTOs;

public record RatingSummaryDTO(string UserId, decimal AverageRating, int ReviewsCount);
