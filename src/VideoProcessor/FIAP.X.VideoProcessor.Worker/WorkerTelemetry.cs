using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace FIAP.X.VideoProcessor.Worker;

internal static class WorkerTelemetry
{
    public const string ServiceName = "video-processor";
    public static readonly ActivitySource Activities = new(ServiceName);
    private static readonly Meter Meter = new(ServiceName);
    private static readonly Counter<long> Jobs = Meter.CreateCounter<long>("video.jobs");

    public static void RecordResult(Activity? activity, string outcome)
    {
        if (outcome != "completed")
            activity?.SetStatus(ActivityStatusCode.Error);

        Jobs.Add(1, new KeyValuePair<string, object?>("outcome", outcome));
    }
}