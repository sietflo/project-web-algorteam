// Клієнт Blazor WebAssembly на справжньому порту: статичні файли з посилання на client,
// а appsettings.json віддає тест — з адресою API і access-токеном у розділі Testing.
public sealed class ClientHost(Func<string> api, string token) : IAsyncDisposable
{
    private WebApplication? app;
    public string Url => app!.Urls.First() + "/";

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = "E2E.Tests" });
        builder.WebHost.UseStaticWebAssets().UseUrls("http://127.0.0.1:0");
        app = builder.Build();
        app.MapWhen(c => c.Request.Path == "/appsettings.json", a => a.Run(c => c.Response.WriteAsJsonAsync(
            new { ProfileApi = new { Enabled = true, BaseUrl = api() }, Testing = new { AccessToken = token } })));
        app.UseBlazorFrameworkFiles();
        app.UseStaticFiles();
        app.MapFallbackToFile("index.html");
        await app.StartAsync();
    }

    public ValueTask DisposeAsync() => app?.DisposeAsync() ?? ValueTask.CompletedTask;
}
