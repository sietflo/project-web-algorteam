using System.Diagnostics;

namespace server.Infrastructure;

public sealed class RequestLog(
    RequestDelegate next,
    ILogger<RequestLog> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();

        await next(context);

        TelemetryLog.RequestCompleted(
            logger,
            context.Request.Method,
            context.Request.Path.ToString(),
            context.Response.StatusCode,
            Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }
}