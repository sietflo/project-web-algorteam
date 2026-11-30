
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Authentication.WebAssembly.Msal.Models;
using MudBlazor.Services;
using client;
using client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// HTTP client for the Blazor application
builder.Services.AddScoped(sp => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
});

// Microsoft Entra ID authentication.
// У e2e-тесті замість нього тестовий вхід: токен приходить з налаштування Testing:AccessToken
if (builder.Configuration["Testing:AccessToken"] is { Length: > 0 } testToken)
{
    builder.AddTestSignIn(testToken);
}
else
{
    builder.Services.AddMsalAuthentication(options =>
    {
        builder.Configuration.Bind("AzureAd", options.ProviderOptions.Authentication);

        options.ProviderOptions.DefaultAccessTokenScopes.Add(
            "api://6b99ada1-1ca0-4f7f-9a81-86cf13b17134/access_as_user");
        options.ProviderOptions.LoginMode = "redirect";
        options.UserOptions.RoleClaim = "roles";
    });
}

// Profile API configuration
var profileApiEnabled =
    builder.Configuration.GetValue<bool>("ProfileApi:Enabled");

var profileApiBaseUrl =
    builder.Configuration["ProfileApi:BaseUrl"];

builder.Services.AddScoped<ProfileApiService>(sp =>
{
    if (profileApiEnabled && !string.IsNullOrWhiteSpace(profileApiBaseUrl))
    {
        var handler = sp.GetRequiredService<AuthorizationMessageHandler>()
            .ConfigureHandler(
                authorizedUrls: new[] { profileApiBaseUrl },
                scopes: new[] { "api://6b99ada1-1ca0-4f7f-9a81-86cf13b17134/access_as_user" }
            );

        // Without IHttpClientFactory the inner handler must be set manually
        handler.InnerHandler = new HttpClientHandler();

        return new ProfileApiService(new HttpClient(handler)
        {
            BaseAddress = new Uri(profileApiBaseUrl)
        });
    }

    return new ProfileApiService(new HttpClient
    {
        BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
    });
});

HttpClient CreateAuthorizedApiClient(IServiceProvider sp, string baseUrl)
{
    var handler = sp.GetRequiredService<AuthorizationMessageHandler>()
        .ConfigureHandler(
            authorizedUrls: new[] { baseUrl },
            scopes: new[] { "api://6b99ada1-1ca0-4f7f-9a81-86cf13b17134/access_as_user" }
        );

    handler.InnerHandler = new HttpClientHandler();

    return new HttpClient(handler)
    {
        BaseAddress = new Uri(baseUrl)
    };
}

builder.Services.AddMudServices();

var apiBaseUrl = profileApiBaseUrl ?? "http://localhost:5127";

builder.Services.AddScoped<ListingStateService>(sp =>
    new ListingStateService(CreateAuthorizedApiClient(sp, apiBaseUrl)));
builder.Services.AddScoped<ProfileStateService>();

builder.Services.AddScoped<IListingHubConnection>(sp =>
{
    var tokenProvider = sp.GetRequiredService<IAccessTokenProvider>();
    return new SignalRListingHubConnection($"{apiBaseUrl}/hubs/listings", tokenProvider);
});
builder.Services.AddScoped<ListingHubClient>();
await builder.Build().RunAsync();
