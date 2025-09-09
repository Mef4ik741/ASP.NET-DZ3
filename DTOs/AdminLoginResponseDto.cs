namespace Auth.API.DTOs;

public record AdminLoginResponseDto(
    string AccessToken,
    AdminInfoDto Admin
);