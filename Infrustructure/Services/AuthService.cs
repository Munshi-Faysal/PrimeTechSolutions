using System.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Application.Interface;
using Dapper;
using Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Shared.DTO;

namespace Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly DapperContext _context;
    private readonly IConfiguration _configuration;

    public AuthService(DapperContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        using var connection = _context.CreateConnection();
        var user = await connection.QuerySingleOrDefaultAsync<UserRow>(new CommandDefinition(
            "dbo.usp_AppUser_LoginByEmail",
            new { Email = request.Email.Trim().ToLowerInvariant() },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));
        if (user is null || !VerifyPassword(request.Password, user.PasswordHash)) return null;

        var expires = DateTime.UtcNow.AddHours(8);
        var key = _configuration["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim("company_id", user.CompanyId.ToString()),
            new Claim("company_name", user.CompanyName)
        };
        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"], audience: _configuration["Jwt:Audience"], claims: claims,
            expires: expires, signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
        return new LoginResponse
        {
            Token = new JwtSecurityTokenHandler().WriteToken(token), ExpiresAtUtc = expires,
            CompanyId = user.CompanyId, CompanyName = user.CompanyName, Email = user.Email
        };
    }

    private static bool VerifyPassword(string password, string encoded)
    {
        var parts = encoded.Split('.');
        if (parts.Length != 3 || parts[0] != "pbkdf2") return false;
        var salt = Convert.FromBase64String(parts[1]);
        var expected = Convert.FromBase64String(parts[2]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private sealed class UserRow
    {
        public int Id { get; set; }
        public int CompanyId { get; set; }
        public string Email { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
    }
}
