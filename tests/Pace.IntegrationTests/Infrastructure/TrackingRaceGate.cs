namespace Pace.IntegrationTests.Infrastructure;

/// <summary>A deterministic pause between reaching a database boundary and releasing it.</summary>
public sealed class TrackingRaceGate
{
    private readonly TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task WaitUntilReachedAsync(CancellationToken ct) => reached.Task.WaitAsync(ct);
    public async Task PauseAsync(CancellationToken ct)
    {
        reached.TrySetResult();
        await released.Task.WaitAsync(ct);
    }
    public void Release() => released.TrySetResult();
}
