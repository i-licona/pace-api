using System.Reflection;
using Pace.Application.Tracking.CompleteTrackUpload;
namespace Pace.Api.Contracts.Tracking;

public sealed record CompleteTrackUploadRequest(Guid? CompletionOperationId, long? ExpectedPointCount, long? LastSequenceNumber)
{
    public CompleteTrackUploadCommand ToCommand(Guid activity) => new(activity, CompletionOperationId, ExpectedPointCount, LastSequenceNumber);
    public static async ValueTask<CompleteTrackUploadRequest> BindAsync(HttpContext context, ParameterInfo parameter)
    {
        using var document = await TrackingRequestReader.DocumentAsync(context);
        var fields = TrackingRequestReader.Object(document.RootElement, ["completionOperationId", "expectedPointCount", "lastSequenceNumber"]);
        return new(TrackingRequestReader.Uuid(fields, "completionOperationId"),
            TrackingRequestReader.Integer(fields, "expectedPointCount"), TrackingRequestReader.Integer(fields, "lastSequenceNumber"));
    }
}
