using MusicServiceApi.Enums;
using MusicServiceApi.Models;
using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Security.Cryptography;

namespace MusicServiceApi.Services;

public interface ITokenService
{
    string GenerateAccessToken(int userId, UserRole role);
    (string RawToken, RefreshToken TokenEntity) GenerateRefreshToken(int userId);
    string HashRefreshToken(string rawToken);
    int GetRefreshTokenExpirationDays();
}

public class TokenService : ITokenService
{
    private readonly string _secret = string.Empty;
    private readonly string _audience = string.Empty;
    private readonly string _issuer = string.Empty;
    private readonly int _accessTokenExpirationMinutes = 15;
    private readonly int _refreshTokenExpirationDays = 30;
    private JsonWebTokenHandler _tokenHandler = new();

    public TokenService(IConfiguration config)
    {
        var jwtConfig = config.GetSection("Jwt")
            ?? throw new InvalidOperationException("Missing configuration for Jwt");

        _secret = jwtConfig["Secret"] ?? throw new InvalidOperationException("Missing configuration for Jwt:Secret");
        _audience = jwtConfig["Audience"] ?? throw new InvalidOperationException("Missing configuration for Jwt:Audience");
        _issuer = jwtConfig["Issuer"] ?? throw new InvalidOperationException("Missing configuration for Jwt:Issuer");
        var accessTokenExpirationMinutes = jwtConfig["AccessTokenExpirationMinutes"]
            ?? throw new InvalidOperationException("Missing configuration for Jwt:AccessTokenExpirationMinutes");
        var refreshTokenExpirationDays = jwtConfig["RefreshTokenExpirationDays"]
            ?? throw new InvalidOperationException("Missing configuration for Jwt:RefreshTokenExpirationDays");

        _accessTokenExpirationMinutes = int.Parse(accessTokenExpirationMinutes);
        _refreshTokenExpirationDays = int.Parse(refreshTokenExpirationDays);

        if (string.IsNullOrEmpty(_secret)
            || string.IsNullOrEmpty(_audience)
            || string.IsNullOrEmpty(_issuer)
            || _accessTokenExpirationMinutes <= 0
            || _refreshTokenExpirationDays <= 0
        )
        {
            throw new InvalidOperationException("Missing or invalid configuration for certain Jwt settings.");
        }
    }

    public string GenerateAccessToken(int userId, UserRole role)
    {
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret)); // symmetric key - used for both token signing and validation
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>()
        {
            new (JwtRegisteredClaimNames.Sub, userId.ToString()),
            new (JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new (ClaimTypes.Role, role.ToString())
        };

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Issuer = _issuer,
            Audience = _audience,
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(_accessTokenExpirationMinutes),
            SigningCredentials = credentials
        };

        return _tokenHandler.CreateToken(tokenDescriptor);
    }

    public (string RawToken, RefreshToken TokenEntity) GenerateRefreshToken(int userId)
    {
        var randomBytes = RandomNumberGenerator.GetBytes(64); // 64 - apparently a standard, 88 chars
        var rawToken = Convert.ToBase64String(randomBytes);

        RefreshToken tokenEntity = new()
        {
            TokenHash = HashRefreshToken(rawToken),
            UserId = userId,
            ExpiresAt = DateTime.UtcNow.AddDays(_refreshTokenExpirationDays)
        };

        return (rawToken, tokenEntity);
    }

    public string HashRefreshToken(string rawToken)
    {
        var byteArr = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(byteArr); // Hex - apparently a standard
    }

    public int GetRefreshTokenExpirationDays()
    {
        return _refreshTokenExpirationDays;
    }
}
