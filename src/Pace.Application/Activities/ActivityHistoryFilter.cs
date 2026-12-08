using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Application.Activities;

public sealed record ActivityHistoryFilter(string? Status,DateTimeOffset? StartedFrom,DateTimeOffset? StartedTo);
public sealed record ActivityHistoryPosition(DateTimeOffset StartedAtUtc,Guid Id);
public sealed record ActivityHistoryPage(IReadOnlyList<ActivitySnapshot> Items,string? NextCursor,bool HasMore);
public interface IActivityHistoryReader
{
    Task<Result<IReadOnlyList<RunningActivity>>> ReadAsync(Guid athlete,ActivityHistoryFilter filter,ActivityHistoryPosition? position,int limit,CancellationToken ct);
}
public interface IActivityHistoryCursorCodec
{
    string Encode(CurrentAthleteIdentity owner,ActivityHistoryFilter filter,ActivityHistoryPosition position);
    Result<ActivityHistoryPosition> Decode(string cursor,CurrentAthleteIdentity owner,ActivityHistoryFilter filter);
}
