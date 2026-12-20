using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace MusicServiceApi.Extensions;

public static class AuthExtensions
{
    public static void AddJwtAuthenticationAndAuthorization(this WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwtOptions =>
            {
                string secret = builder.Configuration["Jwt:Secret"]
                    ?? throw new InvalidOperationException("Configuration for 'Jwt:Secret' is missing");

                var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));

                jwtOptions.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = builder.Configuration["Jwt:Issuer"],
                    ValidateAudience = true,
                    ValidAudience = builder.Configuration["Jwt:Audience"],
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    ValidateLifetime = true
                };
            });

        builder.Services.AddAuthorization();
    }
}
