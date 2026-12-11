using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shuttle.Mediator.OpenTelemetry;

public static class MediatorTelemetry
{
    public const string ActivitySourceName = "Shuttle.Mediator";
    public const string MeterName = "Shuttle.Mediator";

    private static readonly string? Version = typeof(MediatorTelemetry).Assembly.GetName().Version?.ToString();

    public static readonly ActivitySource ActivitySource = new(ActivitySourceName, Version);
    public static readonly Meter Meter = new(MeterName, Version);
}