namespace Pace.Api.Tracking;

public sealed class TrackingOptions
{
    public int MaxBatchPoints { get; set; } = 100;
    public int RequestBodyLimitBytes { get; set; } = 262144;
    public int MaxMissingRanges { get; set; } = 100;
    public int WriteLockTimeoutSeconds { get; set; } = 5;
    public static bool Valid(TrackingOptions value) =>
        value.MaxBatchPoints is >= 1 and <= 100 &&
        value.RequestBodyLimitBytes is >= 1024 and <= 1048576 &&
        value.MaxMissingRanges is >= 1 and <= 100 &&
        value.WriteLockTimeoutSeconds is >= 1 and <= 30;
}
