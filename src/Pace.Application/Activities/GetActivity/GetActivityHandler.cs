using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Application.Activities.GetActivity;

public sealed record GetActivityQuery(Guid Id);
public sealed class GetActivityHandler(ICurrentAthleteResolver resolver,IActivityRepository repository,TimeProvider clock)
{
    public async Task<Result<ActivitySnapshot>> HandleAsync(GetActivityQuery query,CancellationToken ct)
    {
        var owner=await resolver.ResolveAsync(ct);
        if(!owner.IsSuccess)return Result<ActivitySnapshot>.Failure(owner.Error!);
        var activity=await repository.FindByOwnerAsync(query.Id,owner.Value.AthleteId,ct);
        return !activity.IsSuccess?Result<ActivitySnapshot>.Failure(activity.Error!):activity.Value is null?Result<ActivitySnapshot>.Failure(ActivityErrors.NotFound)
            :Result<ActivitySnapshot>.Success(ActivitySnapshot.From(activity.Value,ActivityTimeRules.NormalizeServer(clock.GetUtcNow())));
    }
}
