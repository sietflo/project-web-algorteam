using System.Diagnostics;

namespace server.Infrastructure;

public static class NearBuyTelemetry
{
    public const string SourceName = "NearBuy.Api";

    public static readonly ActivitySource ActivitySource =
        new(SourceName);
}