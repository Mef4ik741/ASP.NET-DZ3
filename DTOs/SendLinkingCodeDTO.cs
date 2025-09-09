namespace Auth.API.DTOs;

public class SendLinkingCodeDTO
{
    public string Username { get; set; } = string.Empty;
    public long TelegramId { get; set; }
    public string Code { get; set; } = string.Empty;
}
