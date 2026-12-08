using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pace.Application.Activities;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackingFoundationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Owned_activity_lock_blocks_normal_updates_until_the_bound_transaction_ends()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        await using var scope = factory.Services.CreateAsyncScope();
        var contexts = scope.ServiceProvider.GetRequiredService<IDbContextFactory<PaceDbContext>>();
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var operation = scope.ServiceProvider.GetRequiredService<TrackingOperationContext>();
        using (operation.Bind(db, data.Owner.AthleteId, data.Activity.Start.ActivityId, TrackingOperationMode.Write))
        {
            var access = scope.ServiceProvider.GetRequiredService<IActivityTrackingAccess>();
            var owned = await access.LockOwnedForTrackingAsync(data.Owner.AthleteId, data.Activity.Start.ActivityId, ct);
            Assert.True(owned.IsSuccess);
            Assert.True(owned.Value.CanReceiveNewPoints);
            Assert.True(owned.Value.CanCompleteUpload);
            Assert.Equal(data.Activity.FinishedAtUtc, owned.Value.FinishedAtUtc);
            Assert.Same(db, operation.Require(data.Owner.AthleteId, data.Activity.Start.ActivityId, true));
            Assert.Throws<InvalidOperationException>(() => operation.Bind(db, data.Owner.AthleteId,
                data.Activity.Start.ActivityId, TrackingOperationMode.Write));
            await using var competitor = await contexts.CreateDbContextAsync(ct);
            await using var otherTx = await competitor.Database.BeginTransactionAsync(ct);
            await competitor.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '100ms'", ct);
            var failure = await Assert.ThrowsAsync<PostgresException>(() => competitor.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE activities.running_activities SET status = status WHERE id = {data.Activity.Start.ActivityId}", ct));
            Assert.Equal(PostgresErrorCodes.LockNotAvailable, failure.SqlState);
            await otherTx.RollbackAsync(ct);
        }
        Assert.Throws<InvalidOperationException>(() => operation.Require(data.Owner.AthleteId, data.Activity.Start.ActivityId));
        await transaction.RollbackAsync(ct);
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }

    [Fact]
    public async Task Read_scope_hides_foreign_activities_rejects_write_access_and_propagates_cancellation()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        await using var scope = factory.Services.CreateAsyncScope();
        var contexts = scope.ServiceProvider.GetRequiredService<IDbContextFactory<PaceDbContext>>();
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var operation = scope.ServiceProvider.GetRequiredService<TrackingOperationContext>();
        var access = scope.ServiceProvider.GetRequiredService<IActivityTrackingAccess>();
        var other = Guid.NewGuid();
        using (operation.Bind(db, other, data.Activity.Start.ActivityId, TrackingOperationMode.Read))
        {
            var hidden = await access.ReadOwnedForTrackingAsync(other, data.Activity.Start.ActivityId, ct);
            Assert.Equal("activity_not_found", hidden.Error?.Code);
            await Assert.ThrowsAsync<InvalidOperationException>(() => access.LockOwnedForTrackingAsync(other, data.Activity.Start.ActivityId, ct));
        }
        using (operation.Bind(db, data.Owner.AthleteId, data.Activity.Start.ActivityId, TrackingOperationMode.Read))
        {
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => access.ReadOwnedForTrackingAsync(
                data.Owner.AthleteId, data.Activity.Start.ActivityId, cancelled.Token));
        }
        await transaction.RollbackAsync(ct);
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }
}
