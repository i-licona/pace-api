using System.Text.Json;
using Pace.Application.Activities;
using Pace.Domain.Activities;
using Pace.Infrastructure.Activities.Persistence;
namespace Pace.Infrastructure.Activities;

internal static class ActivityOutcomeSerializer
{
    private static readonly JsonSerializerOptions Options=new(JsonSerializerDefaults.Web);
    public static ActivityLifecycleOperationRow ToRow(AcceptedActivityOperation operation)=>new()
    {
        IdentityId=operation.IdentityId,OperationId=operation.OperationId,ActivityId=operation.Request.ActivityId,
        SequenceNumber=operation.Request.SequenceNumber,OperationType=operation.Request.Action.ToString(),OccurredAtUtc=operation.Request.OccurredAtUtc,
        ReceivedAtUtc=operation.ReceivedAtUtc,LongGapDetected=operation.LongGapDetected,OutcomeKind=operation.Request.Action.ToString(),
        OutcomeSnapshot=JsonSerializer.Serialize(operation.Snapshot,Options),VersionAfter=operation.VersionAfter
    };
    public static AcceptedActivityOperation FromRow(ActivityLifecycleOperationRow row)
    {
        if(row.SemanticContractVersion!=1||row.OutcomeContractVersion!=1||!Enum.TryParse<ActivityOperationType>(row.OperationType,false,out var action)||!Enum.IsDefined(action)||row.OutcomeKind!=row.OperationType)
            throw new InvalidOperationException("Unsupported accepted activity outcome contract.");
        using var doc=JsonDocument.Parse(row.OutcomeSnapshot);
        string[] names=["id","status","startedAtUtc","finishedAtUtc","elapsedTimeSeconds","movingTimeSeconds","totalPausedSeconds","createdAtUtc","updatedAtUtc","lastSequenceNumber","calculatedAtUtc","processingPending"];
        if(doc.RootElement.ValueKind!=JsonValueKind.Object||doc.RootElement.EnumerateObject().Count()!=names.Length||names.Any(n=>!doc.RootElement.TryGetProperty(n,out _)))
            throw new InvalidOperationException("Invalid accepted activity snapshot.");
        var snapshot=JsonSerializer.Deserialize<ActivitySnapshot>(row.OutcomeSnapshot,Options)??throw new InvalidOperationException("Missing accepted activity snapshot.");
        if(snapshot.Id!=row.ActivityId||snapshot.LastSequenceNumber!=row.SequenceNumber||snapshot.CalculatedAtUtc!=row.OccurredAtUtc||snapshot.ElapsedTimeSeconds<0||snapshot.TotalPausedSeconds<0||snapshot.MovingTimeSeconds<0
            ||snapshot.MovingTimeSeconds!=snapshot.ElapsedTimeSeconds-snapshot.TotalPausedSeconds||!Enum.TryParse<ActivityStatus>(snapshot.Status,false,out var status)||!Enum.IsDefined(status)||snapshot.ProcessingPending!=(status==ActivityStatus.Processing))
            throw new InvalidOperationException("Inconsistent accepted activity snapshot.");
        return new(row.IdentityId,row.OperationId,new(row.ActivityId,action,row.SequenceNumber,row.OccurredAtUtc),row.ReceivedAtUtc,row.LongGapDetected,snapshot,row.VersionAfter);
    }
}
