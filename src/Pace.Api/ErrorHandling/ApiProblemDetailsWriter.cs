using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
namespace Pace.Api.ErrorHandling;

public sealed class ApiProblemDetailsWriter(IOptions<ProblemDetailsOptions> options) : IProblemDetailsWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public bool CanWrite(ProblemDetailsContext context) => context.ProblemDetails.Status is >= 400 and <= 599;
    public async ValueTask WriteAsync(ProblemDetailsContext context)
    {
        var http = context.HttpContext;
        if (http.Items.TryGetValue(ApiProblemResponder.StateKey, out var state) && state is "Failed" or "Completed")
        { http.Abort(); return; }
        options.Value.CustomizeProblemDetails?.Invoke(context);
        http.Response.ContentType = "application/problem+json";
        if (!HttpMethods.IsHead(http.Request.Method))
            await JsonSerializer.SerializeAsync(http.Response.Body, context.ProblemDetails,
                SerializerOptions, http.RequestAborted);
    }
}
