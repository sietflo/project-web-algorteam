using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.TestHost;
using Microsoft.IdentityModel.Tokens;

// Тестовий токен і схема TestJwt, як в ApiFactory: права перевіряють ті самі політики, що й з Entra ID.
public static class TestAuth
{
    private const string Scheme = "TestJwt";
    private const string Issuer = "https://login.microsoftonline.com/70a28522-969b-451f-bdb2-abfea3aaa5bf/v2.0";
    private const string Audience = "api://6b99ada1-1ca0-4f7f-9a81-86cf13b17134";
    private static readonly SymmetricSecurityKey Key =
        new(Encoding.UTF8.GetBytes("super-secret-test-signing-key-for-nearbuy-api-2026!"));

    public static string IssueToken(string scope, string role) => new JwtSecurityTokenHandler().WriteToken(
        new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: new[] { new Claim("scp", scope), new Claim(ClaimTypes.Role, role) },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(Key, SecurityAlgorithms.HmacSha256)));

    public static IWebHostBuilder UseTestTokens(this IWebHostBuilder builder) => builder.ConfigureTestServices(services =>
    {
        services.PostConfigure<AuthenticationOptions>(o =>
            o.DefaultScheme = o.DefaultAuthenticateScheme = o.DefaultChallengeScheme = Scheme);

        services.AddAuthentication().AddJwtBearer(Scheme, o =>
        {
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = Issuer,
                ValidAudience = Audience,
                IssuerSigningKey = Key,
                RoleClaimType = ClaimTypes.Role
            };
            // SignalR у браузері передає токен у query string
            o.Events = new JwtBearerEvents
            {
                OnMessageReceived = c =>
                {
                    if (c.Request.Path.StartsWithSegments(ListingsHub.HubPath))
                    {
                        c.Token = c.Request.Query["access_token"];
                    }
                    return Task.CompletedTask;
                }
            };
        });
    });
}
