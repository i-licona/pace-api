using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pace.Infrastructure.Persistence;
using Pace.Application.Activities;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityPersistenceTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Revised_availability_and_mixed_history_are_owner_scoped_bounded_and_index_compatible()
    {
        var ct = TestContext.Current.CancellationToken;
        var capture = new ActivitySqlCapture();
        using var factory = new PaceApiFactory(postgres.ConnectionString,
            configureServices: services => services.AddDbContextFactory<PaceDbContext>(options => options.AddInterceptors(capture)));
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        for (var i = 0; i < 3; i++) await ActivityProcessingTestData.CreateAsync(factory, client);
        await ActivityHistoryCursorTests.Seed(factory, owner, 105);
        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IActivityRepository>();
        capture.Commands.Clear();
        var available = await repository.HasActiveAsync(owner.AthleteId, ct);
        Assert.True(available.IsSuccess);
        Assert.False(available.Value);
        var sql = Assert.Single(capture.Commands);
        Assert.Contains("athlete_id", sql);
        Assert.Contains("InProgress", sql);
        Assert.Contains("Paused", sql);
        Assert.DoesNotContain("Processing", sql);
        await ActivityLifecycleEndpointTests.Start(factory, client, owner);
        capture.Commands.Clear();
        using var history = await client.GetAsync("/api/v1/activities?limit=20", ct);
        Assert.Equal(200, (int)history.StatusCode);
        var query = Assert.Single(capture.Commands, x => x.Contains("activities.running_activities", StringComparison.Ordinal));
        Assert.Contains("LIMIT", query);
        Assert.DoesNotContain(capture.Commands, x => x.Contains("activities.pause_intervals", StringComparison.Ordinal) ||
            x.Contains("activities.lifecycle_operations", StringComparison.Ordinal) || x.TrimStart().StartsWith("UPDATE", StringComparison.Ordinal));
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync(ct);
        foreach (var status in new[] { "", " AND status='Processing'" })
        {
            await using var command = new NpgsqlCommand("EXPLAIN (FORMAT TEXT) SELECT id FROM activities.running_activities WHERE athlete_id=@owner" + status +
                " AND started_at_utc >= @from AND started_at_utc < @to ORDER BY started_at_utc DESC,id DESC LIMIT 21", connection);
            command.Parameters.AddWithValue("owner", owner.AthleteId);
            command.Parameters.AddWithValue("from", StartActivityEndpointTests.Now().AddDays(-10));
            command.Parameters.AddWithValue("to", StartActivityEndpointTests.Now());
            await using var reader = await command.ExecuteReaderAsync(ct);
            var plan = new List<string>();
            while (await reader.ReadAsync(ct)) plan.Add(reader.GetString(0));
            Assert.Contains(plan, line => line.Contains("Limit", StringComparison.Ordinal));
            Assert.Contains(plan, line => line.Contains("ix_running_activities_history", StringComparison.Ordinal) ||
                line.Contains("ix_running_activities_status_history", StringComparison.Ordinal) || line.Contains("Seq Scan", StringComparison.Ordinal));
        }
    }
    [Fact]
    public async Task Model_constraints_and_additive_migration_preserve_durable_owner_and_journal_shape()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);var owner=await ActivityTestData.RegisterAsync(factory,ct);
        await using var scope=factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PaceDbContext>();Assert.False(db.Database.HasPendingModelChanges());Assert.Empty(await db.Database.GetPendingMigrationsAsync(ct));
        var root=db.Model.FindEntityType(typeof(Pace.Domain.Activities.RunningActivity))!;Assert.True(root.FindProperty("Version")!.IsConcurrencyToken);
        Assert.Equal("status IN ('InProgress','Paused')",Assert.Single(root.GetIndexes(),i=>i.GetDatabaseName()=="ux_running_activities_nonterminal_athlete").GetFilter());
        Assert.Empty(root.GetForeignKeys());
        using var client=owner.Client(factory);var run=await ActivityLifecycleEndpointTests.Start(factory,client,owner);
        using var pause=await ActivityLifecycleEndpointTests.Change(client,run.Id,"pause",2,run.Start.AddMinutes(5));Assert.Equal(200,(int)pause.StatusCode);
        using var finish=await ActivityLifecycleEndpointTests.Change(client,run.Id,"finish",3,run.Start.AddMinutes(10));Assert.Equal(202,(int)finish.StatusCode);
        Assert.Equal(3,await db.ActivityOperations.CountAsync(x=>x.ActivityId==run.Id,ct));Assert.Single(await db.ActivityPauses.Where(x=>x.ActivityId==run.Id&&x.EndedAtUtc!=null).ToListAsync(ct));
        await using var connection=new NpgsqlConnection(postgres.ConnectionString);await connection.OpenAsync(ct);
        foreach(var (sql,state,constraint) in new[]{("UPDATE activities.running_activities SET moving_time_seconds=-1 WHERE id=@id","23514","ck_running_activities_durations"),("UPDATE activities.running_activities SET last_sequence_number=0 WHERE id=@id","23514","ck_running_activities_sequence"),("UPDATE activities.running_activities SET status='Unknown' WHERE id=@id","23514","ck_running_activities_status"),("UPDATE activities.lifecycle_operations SET outcome_snapshot='[]'::jsonb WHERE activity_id=@id","23514","ck_activity_operations_snapshot")})
        {
            await using var command=new NpgsqlCommand(sql,connection);command.Parameters.AddWithValue("id",run.Id);var error=await Assert.ThrowsAsync<PostgresException>(()=>command.ExecuteNonQueryAsync(ct));Assert.Equal(state,error.SqlState);Assert.Equal(constraint,error.ConstraintName);
        }
        await using var delete=new NpgsqlCommand("DELETE FROM activities.running_activities WHERE id=@id",connection);delete.Parameters.AddWithValue("id",run.Id);
        var restricted=await Assert.ThrowsAsync<PostgresException>(()=>delete.ExecuteNonQueryAsync(ct));Assert.Equal("23001",restricted.SqlState);
    }
    [Fact]
    public async Task Accepted_long_gap_is_flagged_and_read_query_is_bounded_without_audit_or_interval_loading()
    {
        var ct=TestContext.Current.CancellationToken;var capture=new ActivitySqlCapture();
        using var factory=new PaceApiFactory(postgres.ConnectionString,configureServices:s=>s.AddDbContextFactory<PaceDbContext>(o=>o.AddInterceptors(capture)));
        var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);
        var id=Guid.NewGuid();var start=StartActivityEndpointTests.Now().AddDays(-10);
        using var created=await client.PostAsJsonAsync("/api/v1/activities",new{activityId=id,operationId=Guid.NewGuid(),sequenceNumber=1,startedAtUtc=start},ct);Assert.Equal(201,(int)created.StatusCode);
        using var pause=await ActivityLifecycleEndpointTests.Change(client,id,"pause",2,start.AddHours(24));Assert.Equal(200,(int)pause.StatusCode);
        var operation=Guid.NewGuid();using var resume=await ActivityLifecycleEndpointTests.Change(client,id,"resume",3,start.AddHours(49),operation);Assert.Equal(200,(int)resume.StatusCode);
        await using(var scope=factory.Services.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<PaceDbContext>();Assert.False((await db.ActivityOperations.SingleAsync(x=>x.ActivityId==id&&x.SequenceNumber==2,ct)).LongGapDetected);Assert.True((await db.ActivityOperations.SingleAsync(x=>x.OperationId==operation,ct)).LongGapDetected);
        }
        capture.Commands.Clear();using var read=await client.GetAsync("/api/v1/activities?limit=20",ct);Assert.Equal(200,(int)read.StatusCode);
        var activityCommands=capture.Commands.Where(x=>x.Contains("activities.running_activities",StringComparison.Ordinal)).ToArray();Assert.Single(activityCommands);Assert.Contains("LIMIT",activityCommands[0]);
        Assert.DoesNotContain(capture.Commands,x=>x.Contains("activities.pause_intervals",StringComparison.Ordinal)||x.Contains("activities.lifecycle_operations",StringComparison.Ordinal)||x.TrimStart().StartsWith("UPDATE",StringComparison.OrdinalIgnoreCase));
    }
}
