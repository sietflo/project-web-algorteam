// API на Kestrel над PostgreSQL у контейнері й клієнт для браузера; токен тесту має роль User.
public sealed class E2EApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly TestDatabase database = new();
    private readonly string token = TestAuth.IssueToken("access_as_user", "User");
    public ClientHost Client { get; }
    public HttpClient Api { get; private set; } = null!;
    public E2EApp() => Client = new(() => Api.BaseAddress!.ToString().TrimEnd('/'), token);
    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseTestTokens()
        .UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString)
        .UseSetting("ClientOrigin", Client.Url.TrimEnd('/'));

    public async Task InitializeAsync()
    {
        await database.InitializeAsync();
        await Client.StartAsync();
        UseKestrel(0);
        (Api = CreateClient()).DefaultRequestHeaders.Authorization = new("Bearer", token);
        Microsoft.Playwright.Program.Main(["install", "--with-deps", "chromium"]);
        Environment.SetEnvironmentVariable("BROWSER", "chromium"); // PageTest обирає браузер за BROWSER
    }

    async Task IAsyncLifetime.DisposeAsync() { await Client.DisposeAsync(); await database.DisposeAsync(); }
}
