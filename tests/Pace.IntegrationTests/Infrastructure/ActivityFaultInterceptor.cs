using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
namespace Pace.IntegrationTests.Infrastructure;

public sealed class ActivityFaultInterceptor(bool afterCommit):DbTransactionInterceptor
{
    private int armed;
    public void Arm()=>Interlocked.Exchange(ref armed,1);
    public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,TransactionEventData data,InterceptionResult result,CancellationToken ct=default)
    {
        if(!afterCommit&&Interlocked.Exchange(ref armed,0)==1)throw new NpgsqlException("PRIVATE-before-commit",new TimeoutException());
        return ValueTask.FromResult(result);
    }
    public override Task TransactionCommittedAsync(DbTransaction transaction,TransactionEndEventData data,CancellationToken ct=default)
    {
        if(afterCommit&&Interlocked.Exchange(ref armed,0)==1)throw new NpgsqlException("PRIVATE-after-commit",new TimeoutException());
        return Task.CompletedTask;
    }
}
