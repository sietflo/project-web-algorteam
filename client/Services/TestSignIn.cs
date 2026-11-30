using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace client.Services;

// Лише для e2e-тестів: браузер не відкриває сторінку входу Entra ID, а API перевіряє токен як завжди.
public static class TestSignIn
{
    public static void AddTestSignIn(this WebAssemblyHostBuilder builder, string token)
    {
        var user = new ClaimsPrincipal(
            new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, "Test user") }, "Testing"));

        builder.Services.AddAuthorizationCore();
        builder.Services.AddSingleton<AuthenticationStateProvider>(new FixedUser(user));
        builder.Services.AddSingleton<IAccessTokenProvider>(new FixedToken(token));
        builder.Services.AddTransient<AuthorizationMessageHandler>();
    }

    private sealed class FixedUser(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(user));
    }

    private sealed class FixedToken(string token) : IAccessTokenProvider
    {
        public ValueTask<AccessTokenResult> RequestAccessToken() =>
            ValueTask.FromResult(Result());

        public ValueTask<AccessTokenResult> RequestAccessToken(AccessTokenRequestOptions options) =>
            ValueTask.FromResult(Result());

        private AccessTokenResult Result() => new(
            AccessTokenResultStatus.Success,
            new AccessToken
            {
                Value = token,
                Expires = DateTimeOffset.UtcNow.AddHours(1),
                GrantedScopes = Array.Empty<string>()
            },
            null,
            null);
    }
}
