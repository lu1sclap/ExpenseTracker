using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.DTOs;
using ExpenseTracker.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace ExpenseTracker.Api.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _config;

    public AuthService(AppDbContext context, IConfiguration config)
    {
        _context = context;
        _config = config;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        // 檢查 Email 是否已被註冊
        var exists = await _context.Users.AnyAsync(u => u.Email == request.Email);
        if (exists)
        {
            throw new InvalidOperationException("此 Email 已經註冊過了。");
        }

        // 將密碼進行雜湊（絕對不要存明碼！）
        var user = new User
        {
            Email = request.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            MonthlyBudget = request.MonthlyBudget,
            // 順手幫新使用者建立預設分類，體驗更好
            Categories = new List<Category>
            {
                new() { Name = "餐飲", Type = "Expense" },
                new() { Name = "交通", Type = "Expense" },
                new() { Name = "薪資", Type = "Income" }
            }
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // 註冊成功直接簽發 Token，讓使用者不用再登入一次
        return GenerateJwtToken(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == request.Email);

        // 帳號不存在或密碼驗證失敗，統一回傳相同訊息（避免被探測哪些 Email 有註冊）
        if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedAccessException("Email 或密碼錯誤。");
        }

        return GenerateJwtToken(user);
    }

    private AuthResponse GenerateJwtToken(User user)
    {
        var jwtKey = _config["Jwt:Key"]!;
        var issuer = _config["Jwt:Issuer"];
        var audience = _config["Jwt:Audience"];
        var expireMinutes = _config.GetValue<int>("Jwt:ExpireMinutes", 60);

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        // Claims 就是塞進 Token 裡面的「使用者身分資訊」
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var expiresAt = DateTime.UtcNow.AddMinutes(expireMinutes);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials
        );

        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        return new AuthResponse(user.Id, user.Email, tokenString, expiresAt);
    }
}
