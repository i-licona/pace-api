using System.Reflection;
using System.Text.Json.Serialization;
using Pace.Application.Tracking.UploadTrackBatch;
namespace Pace.Api.Contracts.Tracking;

public sealed record UploadTrackBatchRequest(Guid? BatchId, IReadOnlyList<TrackPointRequest>? Points)
{
    [JsonIgnore] public int? DeclaredPointCount { get; init; }
    public UploadTrackBatchCommand ToCommand(Guid activityId) => new(activityId, BatchId,
        Points?.Select(p => p.ToInput()).ToArray(), DeclaredPointCount);
    public static ValueTask<UploadTrackBatchRequest> BindAsync(HttpContext context, ParameterInfo parameter) =>
        TrackingRequestReader.ReadBatchAsync(context);
}
