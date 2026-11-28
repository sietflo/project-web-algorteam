using Microsoft.Extensions.Logging;

namespace server.Infrastructure;

public static partial class TelemetryLog
{
    [LoggerMessage(
        EventId = 1001,
        Level = LogLevel.Information,
        Message = "{Method} {Path} -> {StatusCode} in {ElapsedMs:0} ms")]
    public static partial void RequestCompleted(
        ILogger logger,
        string method,
        string path,
        int statusCode,
        double elapsedMs);

    [LoggerMessage(
        EventId = 1002,
        Level = LogLevel.Information,
        Message = "Initializing NearBuy API server")]
    public static partial void ServerInitializing(
        ILogger logger);

    [LoggerMessage(
        EventId = 1003,
        Level = LogLevel.Information,
        Message = "Health check requested")]
    public static partial void HealthCheckRequested(
        ILogger logger);

    [LoggerMessage(
        EventId = 1004,
        Level = LogLevel.Information,
        Message = "NearBuy API server configured successfully")]
    public static partial void ServerConfigured(
        ILogger logger);

    [LoggerMessage(
        EventId = 1005,
        Level = LogLevel.Information,
        Message = "SignalR broadcast completed for listing {ListingId} to group {GroupName}")]
    public static partial void ListingBroadcastCompleted(
        ILogger logger,
        int listingId,
        string groupName);
}