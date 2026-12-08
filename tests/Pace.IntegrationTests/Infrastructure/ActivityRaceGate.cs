namespace Pace.IntegrationTests.Infrastructure;

public sealed class ActivityRaceGate(int participants)
{
    private readonly TaskCompletionSource all = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int remaining=participants;
    public async Task ArriveAsync(CancellationToken ct)
    {
        if(Interlocked.Decrement(ref remaining)==0)all.TrySetResult();
        await all.Task.WaitAsync(ct);
    }
}
