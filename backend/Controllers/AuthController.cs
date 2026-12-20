using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AgroResearch.Services;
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
    private readonly AccountService _accounts;

    public AuthController(ApplicationDbContext context, IConfiguration configuration, AccountService accounts)
    {
        _context = context;
        _accounts = accounts;
        _configuration = configuration;
    }

    public record LoginRequest(string Email, string Password);

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await _accounts.AuthenticateAsync(request.Email, request.Password);
        if (user == null) return Unauthorized(new { message = "Неверная почта или пароль." });

        var expires = DateTime.UtcNow.AddHours(8);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
        var claims = AccountService.ClaimsFor(user);
        var token = new JwtSecurityToken(
            claims: claims,
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return Ok(new
        {
            token = new JwtSecurityTokenHandler().WriteToken(token),
            expiresAt = expires,
            user = new { user.Id, user.Email, user.Role, user.FullName }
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
            .Select(item => new { item.Id, item.Email, item.Role, item.FullName })
            .SingleOrDefaultAsync();
        if (user == null) return Unauthorized();
        return Ok(user);
    }
}
