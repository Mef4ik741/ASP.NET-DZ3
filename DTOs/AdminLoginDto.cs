namespace Auth.API.DTOs;

public record AdminLoginDto(
    string UsernameOrEmail,
    string Password
);