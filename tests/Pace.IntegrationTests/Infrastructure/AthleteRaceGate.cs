namespace Pace.IntegrationTests.Infrastructure;

// A fresh gate is scoped to one race scenario; no timing assumptions or production hooks.
public sealed class AthleteRaceGate(int participants)
{
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int remaining = participants;
    public async Task ArriveAsync(CancellationToken ct)
    {
        if (Interlocked.Decrement(ref remaining) == 0) ready.TrySetResult();
        await ready.Task.WaitAsync(ct);
    }
}
