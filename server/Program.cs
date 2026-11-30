using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;
using server.Infrastructure;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

// 1. Конфігурація логування (в консоль і дебаггер)
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

// OpenTelemetry and Azure Application Insights
var applicationInsightsConnectionString =
    Environment.GetEnvironmentVariable("APPLICATIONINSIGHTS_CONNECTION_STRING");

var openTelemetry = builder.Services.AddOpenTelemetry()
    .WithTracing(tracing =>
        tracing.AddSource(NearBuyTelemetry.SourceName));

if (!string.IsNullOrWhiteSpace(applicationInsightsConnectionString))
{
    openTelemetry.UseAzureMonitor(options =>
    {
        options.ConnectionString = applicationInsightsConnectionString;
    });
}

// 2. Конфігурація CORS (дозволяємо запити від Blazor WASM: локально та в Azure)
var allowedOrigins = new List<string>
{
    "http://localhost:5042",
    "https://localhost:7134",
    "https://stnearbuy8862.z28.web.core.windows.net"
};

// e2e-тест віддає клієнт на вільному порту, тож його адресу задає налаштування ClientOrigin
if (builder.Configuration["ClientOrigin"] is { Length: > 0 } clientOrigin)
{
    allowedOrigins.Add(clientOrigin);
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorClient", policy =>
    {
        policy.WithOrigins(allowedOrigins.ToArray())
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// 3. Аутентифікація та політики авторизації (Microsoft Entra ID — Блок 3)
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(options =>
    {
        builder.Configuration.Bind("AzureAd", options);
        options.TokenValidationParameters.ValidAudiences = new[]
        {
            "6b99ada1-1ca0-4f7f-9a81-86cf13b17134",
            "api://6b99ada1-1ca0-4f7f-9a81-86cf13b17134"
        };
        var existingOnMessageReceived = options.Events?.OnMessageReceived;
        options.Events ??= new JwtBearerEvents();
        options.Events.OnMessageReceived = async context =>
        {
            if (existingOnMessageReceived is not null)
                await existingOnMessageReceived(context);

            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments(server.Features.Listings.ListingsHub.HubPath))
            {
                context.Token = accessToken;
            }
        };
    },
    options => { builder.Configuration.Bind("AzureAd", options); });

builder.Services.AddAuthorizationBuilder()
    // 3а: Читання вимагає scope access_as_user
    .AddPolicy("ReadListings", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireScope("access_as_user");
    })
    // 3б: Кожна операція зміни вимагає ще й ролі з історій користувача
    .AddPolicy("WriteListings", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireScope("access_as_user");
        policy.RequireRole("User", "Admin");
    });

// Додаємо підтримку OpenAPI, ProblemDetails і валідації
builder.Services.AddProblemDetails().AddValidation().AddOpenApi();
builder.Services.AddSignalR();

// Підключення PostgreSQL через Entity Framework Core
builder.Services.AddDbContext<AppDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Database connection string is missing.");

    options.UseNpgsql(connectionString);
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await DevelopmentDataSeeder.SeedAsync(db);
}

// Логер для відслідковування старту сервера
var logger = app.Services.GetRequiredService<ILogger<Program>>();
TelemetryLog.ServerInitializing(logger);

// Настройка HTTP-пайплайна
// Лог кожного запиту: метод, шлях, код і тривалість
app.UseMiddleware<RequestLog>();

// Помилки й коди відповіді повертаються як ProblemDetails
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

/*if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
*/
// Підключаємо правило CORS (обов'язково ДО UseAuthentication)
app.UseCors("AllowBlazorClient");

// Підключаємо перевірку JWT-токенів та політик доступу
app.UseAuthentication();
app.UseAuthorization();

// Базовий ендпойнт для Health Check + логування (залишаємо відкритим)
app.MapGet("/health", (ILogger<Program> log) =>
{
    TelemetryLog.HealthCheckRequested(log);
    return Results.Ok(new { Status = "Healthy", Timestamp = DateTime.UtcNow });
})
.WithName("HealthCheck");

// Оголошення: /api/listings
app.MapListings();
app.MapHub<server.Features.Listings.ListingsHub>(server.Features.Listings.ListingsHub.HubPath);

TelemetryLog.ServerConfigured(logger);

app.Run();

// Потрібно, щоб інтеграційні тести могли запустити сервер
public partial class Program;