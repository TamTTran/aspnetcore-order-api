using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using OrderApi.Dtos;

namespace OrderApi.Services;

public interface ITokenService
{
    LoginResponse? Login(LoginRequest request);
}

/// <summary>
/// Demo token issuer. Users come from configuration ("DemoUsers") so the sample runs without an identity store.
/// In a real project this would sit behind ASP.NET Core Identity or an external IdP.
/// </summary>
public class TokenService : ITokenService
{
    private readonly IConfiguration _config;

    public TokenService(IConfiguration config) => _config = config;

    public LoginResponse? Login(LoginRequest request)
    {
        var user = _config.GetSection("DemoUsers").GetChildren()
            .FirstOrDefault(u => u["Username"] == request.Username && u["Password"] == request.Password);
        if (user is null) return null;

        var jwt = _config.GetSection("Jwt");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["Key"]!));
        var expires = DateTime.UtcNow.AddMinutes(int.Parse(jwt["ExpiresMinutes"] ?? "60"));

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, request.Username),
            new Claim(ClaimTypes.Name, request.Username),
            new Claim(ClaimTypes.Role, user["Role"] ?? "Sales")
        };

        var token = new JwtSecurityToken(
            issuer: jwt["Issuer"],
            audience: jwt["Audience"],
            claims: claims,
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
