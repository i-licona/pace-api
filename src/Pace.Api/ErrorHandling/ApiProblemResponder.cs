using Pace.Application.Common;
namespace Pace.Api.ErrorHandling;

public sealed class ApiProblemResponder(IProblemDetailsService service, ILogger<ApiProblemResponder> logger)
{
    public static readonly object StateKey = new();
    public async Task<bool> WriteAsync(HttpContext context, ErrorDescriptor error, IReadOnlyList<ValidationFailure>? failures = null, ApplicationErrorDetails? details = null)
    {
        if (context.Items.ContainsKey(StateKey) || context.Response.HasStarted || context.RequestAborted.IsCancellationRequested)
            return false;
        if (context.Response.ContentLength is > 0 || context.Response.ContentType is not null) return false;
        if (error.Status is < 400 or > 599) return false;
        var mapped = ProblemExtensionMapper.Map(error, details);
        error = mapped.Descriptor;
        if (error.Code == "internal_error") failures = null;
        var problem = ErrorCatalog.Problem(error, context);
        foreach (var extension in mapped.Extensions) problem.Extensions[extension.Key] = extension.Value;
        if (failures is { Count: > 0 })
        {
            var safe = failures.Distinct().OrderBy(x => x.Field, StringComparer.Ordinal).ThenBy(x => x.Code, StringComparer.Ordinal).ToArray();
            problem.Extensions["errors"] = safe.GroupBy(x => x.Field).ToDictionary(g => g.Key, g => g.Select(x => x.Message).Distinct().ToArray());
            problem.Extensions["validationErrors"] = safe;
        }
        context.Response.StatusCode = error.Status;
        context.Response.Headers.CacheControl = "no-store";
        context.Items[StateKey] = "Writing";
        try
        {
            if (!await service.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem }))
                throw new InvalidOperationException("No problem writer available.");
            context.Items[StateKey] = "Completed";
            return true;
        }
        catch (Exception)
        {
            context.Items[StateKey] = "Failed";
            logger.LogError("Problem response failed for trace {TraceId}", context.TraceIdentifier);
            context.Abort();
            throw;
        }
    }
}
