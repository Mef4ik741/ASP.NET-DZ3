using Auth.API.Controllers;
using Auth.API.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace Auth.API.Services.Interfaces;

public interface IAdminService
{
    Task<IActionResult> RegisterAdmin(AdminRegisterDto dto);
    Task<IActionResult> LoginAdmin(AdminLoginDto dto);
}