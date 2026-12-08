using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Pace.Api.Contracts.Activities;
using Pace.Api.Tracking;

namespace Pace.Api.Contracts.Tracking;

internal static class TrackingRequestReader
{
    public static async ValueTask<UploadTrackBatchRequest> ReadBatchAsync(HttpContext context)
    {
        using var document = await DocumentAsync(context);
        var values = Object(document.RootElement, ["batchId", "points"]);
        var batch = Uuid(values, "batchId");
        if (!values.TryGetValue("points", out var raw) || raw.ValueKind == JsonValueKind.Null) return new(batch, null);
        if (raw.ValueKind != JsonValueKind.Array) throw Bad();
        if (raw.GetArrayLength() > 100) return new(batch, []) { DeclaredPointCount = raw.GetArrayLength() };
        var points = new List<TrackPointRequest>();
        foreach (var point in raw.EnumerateArray())
        {
            var fields = Object(point, ["sequenceNumber", "latitude", "longitude", "recordedAtUtc",
                "altitudeMeters", "accuracyMeters", "speedMetersPerSecond", "headingDegrees"]);
            points.Add(new(Integer(fields, "sequenceNumber"), Number(fields, "latitude"), Number(fields, "longitude"),
                ActivityTimestampParser.Parse(Text(fields, "recordedAtUtc")), Number(fields, "altitudeMeters"),
                Number(fields, "accuracyMeters"), Number(fields, "speedMetersPerSecond"), Number(fields, "headingDegrees")));
        }
        return new(batch, points.AsReadOnly());
    }

    internal static async Task<JsonDocument> DocumentAsync(HttpContext context)
    {
        if (context.Request.ContentLength == 0 || context.Features.Get<IHttpRequestBodyDetectionFeature>() is { CanHaveBody: false })
            throw Bad();
        if (!MediaTypeHeaderValue.TryParse(context.Request.ContentType, out var type) ||
            !string.Equals(type.MediaType.Value, "application/json", StringComparison.OrdinalIgnoreCase))
            throw new BadHttpRequestException("Unsupported tracking content type.", 415);
        var maximum = context.RequestServices.GetRequiredService<IOptions<TrackingOptions>>().Value.RequestBodyLimitBytes;
        if (context.Request.ContentLength > maximum) throw new BadHttpRequestException("Tracking body is too large.", 413);
        using var bytes = new MemoryStream();
        var buffer = new byte[Math.Min(maximum + 1, 8192)];
        int length;
        while ((length = await context.Request.Body.ReadAsync(buffer, context.RequestAborted)) != 0)
        {
            if (bytes.Length + length > maximum) throw new BadHttpRequestException("Tracking body is too large.", 413);
            bytes.Write(buffer, 0, length);
        }
        try { return JsonDocument.Parse(bytes.ToArray()); }
        catch (JsonException) { throw Bad(); }
    }

    internal static Dictionary<string, JsonElement> Object(JsonElement value, IReadOnlyList<string> names)
    {
        if (value.ValueKind != JsonValueKind.Object) throw Bad();
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject())
            if (!names.Contains(property.Name, StringComparer.Ordinal) || !fields.TryAdd(property.Name, property.Value)) throw Bad();
        return fields;
    }
    internal static Guid? Uuid(Dictionary<string, JsonElement> fields, string name)
    {
        if (!fields.TryGetValue(name, out var value) || value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind != JsonValueKind.String || !value.TryGetGuid(out var id)) throw Bad();
        return id;
    }
    internal static long? Integer(Dictionary<string, JsonElement> fields, string name)
    {
        if (!fields.TryGetValue(name, out var value) || value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var number)) throw Bad();
        return number;
    }
    private static double? Number(Dictionary<string, JsonElement> fields, string name)
    {
        if (!fields.TryGetValue(name, out var value) || value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var number)) throw Bad();
        return number;
    }
    private static string? Text(Dictionary<string, JsonElement> fields, string name)
    {
        if (!fields.TryGetValue(name, out var value) || value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind != JsonValueKind.String) throw Bad();
        return value.GetString();
    }
    internal static BadHttpRequestException Bad() => new("Invalid tracking body.", 400);
}
