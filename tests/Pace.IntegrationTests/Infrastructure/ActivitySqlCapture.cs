using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
namespace Pace.IntegrationTests.Infrastructure;

public sealed class ActivitySqlCapture:DbCommandInterceptor
{
    public ConcurrentQueue<string> Commands{get;}=new();
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken ct=default)
    {Commands.Enqueue(command.CommandText);return ValueTask.FromResult(result);}
}
