using Microsoft.AspNetCore.Diagnostics;
namespace Pace.Api.ErrorHandling;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, ApiProblemResponder responder) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (context.Items.ContainsKey(ApiProblemResponder.StateKey))
        { context.Abort(); throw new OperationCanceledException(context.RequestAborted); }
        if (context.Response.HasStarted || context.RequestAborted.IsCancellationRequested)
        { context.Abort(); throw new OperationCanceledException(context.RequestAborted); }
        var descriptor = exception is BadHttpRequestException bad ? ErrorCatalog.Status(bad.StatusCode) : ErrorCatalog.Status(500);
        if (descriptor.Status == 500)
            logger.LogError("Unhandled {ExceptionType} for trace {TraceId}; code {ErrorCode}", exception.GetType().FullName, context.TraceIdentifier, descriptor.Code);
        return await responder.WriteAsync(context, descriptor);
    }
}
