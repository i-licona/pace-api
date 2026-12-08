using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
namespace Pace.IntegrationTests.Infrastructure;

public sealed class TrackingReadGateInterceptor : DbCommandInterceptor
{
    private int armed;
    public TrackingRaceGate Gate { get; } = new();
    public void Arm() => Interlocked.Exchange(ref armed, 1);
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
    {
        if (command.CommandText.Contains("FROM tracking.track_uploads", StringComparison.Ordinal) && Interlocked.Exchange(ref armed, 0) == 1)
            await Gate.PauseAsync(ct);
        return result;
    }
}
