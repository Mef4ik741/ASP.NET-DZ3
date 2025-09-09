using Microsoft.AspNetCore.Mvc;
using Auth.Data.Data;
using Auth.Data.Data.Models;
using System.Threading.Tasks;
using System;
using Microsoft.EntityFrameworkCore;
using BCrypt.Net;
using Auth.API.Services.Interfaces;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Linq;
using Auth.API.DTOs;

namespace Auth.API.Controllers
{
    [ApiController]
    [Route("api/admin")]
    public class AdminController : ControllerBase
    {
        private readonly AuthDbContext _context;
        private readonly ITokenService _tokenService;
        private readonly IConfiguration _configuration;
        private readonly IAdminService _adminService;
        private readonly IUserService _userService;

        public AdminController(AuthDbContext context, ITokenService tokenService, IConfiguration configuration, IAdminService adminService, IUserService userService)
        {
            _context = context;
            _tokenService = tokenService;
            _configuration = configuration;
            _adminService = adminService;
            _userService = userService;
            Console.WriteLine("[DEBUG] AdminController instantiated");
        }

        [HttpPost("register")]
        public async Task<IActionResult> RegisterAdmin([FromBody] AdminRegisterDto dto)
        {
            return await _adminService.RegisterAdmin(dto);
        }

        [HttpPost("login")]
        public async Task<IActionResult> LoginAdmin([FromBody] AdminLoginDto dto)
        {
            return await _adminService.LoginAdmin(dto);
        }

        [HttpGet("users")]
        public async Task<IActionResult> GetUsers()
        {
            return await _userService.GetUsers();
        }

        [HttpGet("users/search")]
        public async Task<IActionResult> SearchUsers([FromQuery] string query)
        {
            return await _userService.SearchUsers(query);
        }

        [HttpGet("stats")]
        public async Task<IActionResult> GetStats()
        {
            return await _userService.GetStats();
        }

        [HttpGet("roles")]
        public async Task<IActionResult> GetRoles()
        {
            return await _userService.GetRoles();
        }

        [HttpPost("users")]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
        {
            return await _userService.CreateUser(request);
        }

        [HttpPut("usersUpdate/{id}")]
        public async Task<IActionResult> UpdateUser([FromRoute] string id, [FromBody] UpdateUserRequest request)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest(new { message = "Id обязателен" });

            return await _userService.UpdateUser(id, request);
        }

        [HttpDelete("usersDelete/{id}")]
        public async Task<IActionResult> DeleteUser([FromRoute] string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest(new { message = "Id обязателен" });

            return await _userService.DeleteUser(id);
        }
    }

    /*public class AdminRegisterDto
    {
        public string Name { get; set; }
        public string Surname { get; set; }
        public string Username { get; set; }
        public string Email { get; set; }
        public string Password { get; set; }
    }

    public class AdminLoginDto
    {
        public string UsernameOrEmail { get; set; }
        public string Password { get; set; }
    }

    public class AdminLoginResponseDto
    {
        public string AccessToken { get; set; }
        public AdminInfoDto Admin { get; set; }
    }

    public class AdminInfoDto
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Surname { get; set; }
        public string Username { get; set; }
        public string Email { get; set; }
        public List<string> Roles { get; set; }
    }*/
}