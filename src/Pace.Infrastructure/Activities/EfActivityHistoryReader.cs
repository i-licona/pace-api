using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pace.Application.Activities;
using Pace.Application.Common;
using Pace.Domain.Activities;
using Pace.Infrastructure.Persistence;
namespace Pace.Infrastructure.Activities;

public sealed class EfActivityHistoryReader(IDbContextFactory<PaceDbContext> factory):IActivityHistoryReader
{
    public async Task<Result<IReadOnlyList<RunningActivity>>> ReadAsync(Guid athlete,ActivityHistoryFilter filter,ActivityHistoryPosition? position,int limit,CancellationToken ct)
    {
        try
        {
            await using var db=await factory.CreateDbContextAsync(ct);
            var query=db.RunningActivities.AsNoTracking().Where(a=>a.AthleteId==athlete);
            if(filter.Status is {} status){var state=Enum.Parse<ActivityStatus>(status);query=query.Where(a=>a.Status==state);}
            if(filter.StartedFrom is {} from)query=query.Where(a=>a.StartedAtUtc>=from);
            if(filter.StartedTo is {} to)query=query.Where(a=>a.StartedAtUtc<to);
            if(position is {} p)query=query.Where(a=>EF.Functions.LessThan(ValueTuple.Create(a.StartedAtUtc,a.Id),ValueTuple.Create(p.StartedAtUtc,p.Id)));
            return Result<IReadOnlyList<RunningActivity>>.Success(await query.OrderByDescending(a=>a.StartedAtUtc).ThenByDescending(a=>a.Id).Take(limit+1).ToArrayAsync(ct));
        }
        catch(Exception e)when(e is NpgsqlException{IsTransient:true} or InvalidOperationException{InnerException:NpgsqlException{IsTransient:true}})
        {return Result<IReadOnlyList<RunningActivity>>.Failure(ActivityErrors.Unavailable);}
    }
}
