using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Pace.Application.Health;

namespace Pace.Infrastructure.Persistence;

internal sealed class EfDatabaseReadinessProbe(
    PaceDbContext dbContext,
    IConfiguration configuration) : IDatabaseReadinessProbe
{
    public Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("Pace")))
        {
            return Task.FromResult(false);
        }

        return TryCanConnectAsync(cancellationToken);
    }

    private async Task<bool> TryCanConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await dbContext.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception exception) when (
            exception is ArgumentException or DbException or InvalidOperationException)
        {
            return false;
        }
    }
}