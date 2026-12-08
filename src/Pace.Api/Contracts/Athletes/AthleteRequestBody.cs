using System.Text.Json;
using Microsoft.Net.Http.Headers;
using Microsoft.AspNetCore.Http.Features;
namespace Pace.Api.Contracts.Athletes;

internal static class AthleteRequestBody
{
    public static async ValueTask<T> ReadAsync<T>(HttpContext context)
    {
        if (context.Features.Get<IHttpRequestBodyDetectionFeature>() is { CanHaveBody: false })
            throw new BadHttpRequestException("A profile body is required.", StatusCodes.Status400BadRequest);
        if (!MediaTypeHeaderValue.TryParse(context.Request.ContentType, out var type) ||
            !string.Equals(type.MediaType.Value, "application/json", StringComparison.OrdinalIgnoreCase))
            throw new BadHttpRequestException("Unsupported profile content type.", StatusCodes.Status415UnsupportedMediaType);
        try
        {
            return await context.Request.ReadFromJsonAsync<T>(context.RequestAborted)
                ?? throw new BadHttpRequestException("A profile body is required.", StatusCodes.Status400BadRequest);
        }
        catch (JsonException)
        {
            throw new BadHttpRequestException("Invalid profile body.", StatusCodes.Status400BadRequest);
        }
    }
}
