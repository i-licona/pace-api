using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Pace.IntegrationTests.Infrastructure;

/// <summary>Arm after actor/activity setup so only the operation under test is interrupted.</summary>
public sealed class TrackingFaultInterceptor(bool afterActualCommit) : DbTransactionInterceptor
{
    private int armed;
    public void Arm() => Interlocked.Exchange(ref armed, 1);
    public override ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken ct = default)
    {
        if (!afterActualCommit && Interlocked.Exchange(ref armed, 0) == 1)
            throw new NpgsqlException("PRIVATE-tracking-before-commit", new TimeoutException());
        return ValueTask.FromResult(result);
    }
    public override Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken ct = default)
    {
        if (afterActualCommit && Interlocked.Exchange(ref armed, 0) == 1)
            throw new NpgsqlException("PRIVATE-tracking-after-actual-commit", new TimeoutException());
        return Task.CompletedTask;
    }
}
