using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;

namespace Pace.IntegrationTests.Infrastructure;

public sealed record ActivityStartInput(Guid ActivityId, Guid OperationId, long SequenceNumber, DateTimeOffset StartedAtUtc);
public sealed record ActivityPersistedSnapshot(string Root, string Pauses, string Operations);
public sealed record ActivityProcessingTestData(
    ActivityStartInput Start, Guid FinishOperationId, long FinishSequence, DateTimeOffset FinishedAtUtc,
    string StartJson, string FinishJson, ActivityPersistedSnapshot Persisted)
{
    public static async Task<ActivityProcessingTestData> CreateAsync(
        PaceApiFactory factory, HttpClient client, bool paused = false)
    {
        var ct = TestContext.Current.CancellationToken;
        var at = Pace.IntegrationTests.Activities.StartActivityEndpointTests.Now().AddHours(-4);
        var start = new ActivityStartInput(Guid.NewGuid(), Guid.NewGuid(), 1, at);
        using var created = await client.PostAsJsonAsync("/api/v1/activities", start, ct);
        Assert.Equal(201, (int)created.StatusCode);
        var startJson = await created.Content.ReadAsStringAsync(ct);
        if (paused)
        {
            using var pause = await Pace.IntegrationTests.Activities.ActivityLifecycleEndpointTests.Change(
                client, start.ActivityId, "pause", 2, at.AddMinutes(5));
            Assert.Equal(200, (int)pause.StatusCode);
        }
        var operation = Guid.NewGuid();
        var sequence = paused ? 3 : 2;
        var finishAt = at.AddMinutes(10);
        using var finished = await Pace.IntegrationTests.Activities.ActivityLifecycleEndpointTests.Change(
            client, start.ActivityId, "finish", sequence, finishAt, operation);
        Assert.Equal(202, (int)finished.StatusCode);
        return new(start, operation, sequence, finishAt, startJson,
            await finished.Content.ReadAsStringAsync(ct), await CaptureAsync(factory, start.ActivityId));
    }

    public static async Task<ActivityPersistedSnapshot> CaptureAsync(PaceApiFactory factory, Guid id)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        return new(
            JsonSerializer.Serialize(await db.RunningActivities.AsNoTracking().SingleAsync(x => x.Id == id, ct)),
            JsonSerializer.Serialize(await db.ActivityPauses.AsNoTracking().Where(x => x.ActivityId == id).OrderBy(x => x.Id).ToArrayAsync(ct)),
            JsonSerializer.Serialize(await db.ActivityOperations.AsNoTracking().Where(x => x.ActivityId == id).OrderBy(x => x.SequenceNumber).ToArrayAsync(ct)));
    }
}
