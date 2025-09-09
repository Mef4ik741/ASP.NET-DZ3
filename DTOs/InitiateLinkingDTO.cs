namespace Auth.API.DTOs;

public class InitiateLinkingDTO
{
    public string Username { get; set; } = string.Empty;
    public string TelegramUsername { get; set; } = string.Empty;
}
