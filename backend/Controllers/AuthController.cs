using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AgroResearch.Data;
using AgroResearch.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace AgroResearch.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IConfiguration _configuration;

    public AuthController(ApplicationDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public record LoginRequest(string Username, string Password);

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await _context.Users.SingleOrDefaultAsync(item => item.Username == request.Username);
        if (user == null)
        {
            return Unauthorized(new { message = "Неверный логин или пароль." });
        }

        if (string.IsNullOrEmpty(user.Password) || user.Password != request.Password)
        {
            return Unauthorized(new { message = "Неверный логин или пароль." });
        }

        var expires = DateTime.UtcNow.AddHours(8);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName)
        };
        var token = new JwtSecurityToken(
            claims: claims,
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return Ok(new
        {
            token = new JwtSecurityTokenHandler().WriteToken(token),
            expiresAt = expires,
            user = new { user.Id, user.Username, user.FullName }
        });
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            return Unauthorized();
        }
        var user = await _context.Users.Where(item => item.Id == id)
            .Select(item => new { item.Id, item.Username, item.FullName })
            .SingleOrDefaultAsync();
        if (user == null) return Unauthorized();
        return Ok(user);
    }
}
