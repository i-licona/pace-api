using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;
namespace Pace.Api.Contracts.Activities;

internal static class ActivityRequestBody
{
    public static async ValueTask<T> ReadAsync<T>(HttpContext context)
    {
        if(context.Features.Get<IHttpRequestBodyDetectionFeature>() is {CanHaveBody:false})throw new BadHttpRequestException("An operation body is required.",400);
        if(!MediaTypeHeaderValue.TryParse(context.Request.ContentType,out var type)||!string.Equals(type.MediaType.Value,"application/json",StringComparison.OrdinalIgnoreCase))throw new BadHttpRequestException("Unsupported operation content type.",415);
        try{return await context.Request.ReadFromJsonAsync<T>(context.RequestAborted)??throw new BadHttpRequestException("An operation body is required.",400);}
        catch(JsonException){throw new BadHttpRequestException("Invalid operation body.",400);}
    }
    public static Dictionary<string,JsonElement> Object(ref Utf8JsonReader reader,bool start)
    {
        using var document=JsonDocument.ParseValue(ref reader);
        if(document.RootElement.ValueKind!=JsonValueKind.Object)throw new JsonException("Expected an operation object.");
        var values=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(var property in document.RootElement.EnumerateObject())
        {
            var allowed=property.Name is "operationId" or "sequenceNumber"||(start?property.Name is "activityId" or "startedAtUtc":property.Name=="occurredAtUtc");
            if(!allowed||!values.TryAdd(property.Name,property.Value.Clone()))throw new JsonException("Unknown or duplicate operation field.");
        }
        return values;
    }
    public static Guid? Uuid(Dictionary<string,JsonElement> values,string name)
    {
        if(!values.TryGetValue(name,out var value)||value.ValueKind==JsonValueKind.Null)return null;
        if(value.ValueKind!=JsonValueKind.String||!value.TryGetGuid(out var uuid))throw new JsonException("Invalid UUID representation.");
        return uuid;
    }
    public static long? Sequence(Dictionary<string,JsonElement> values)
    {
        if(!values.TryGetValue("sequenceNumber",out var value)||value.ValueKind==JsonValueKind.Null)return null;
        if(value.ValueKind!=JsonValueKind.Number||!value.TryGetInt64(out var sequence))throw new JsonException("Expected an integer sequence.");
        return sequence;
    }
    public static string? Time(Dictionary<string,JsonElement> values,string name)
    {
        if(!values.TryGetValue(name,out var value)||value.ValueKind==JsonValueKind.Null)return null;
        if(value.ValueKind!=JsonValueKind.String)throw new JsonException("Expected a timestamp string.");
        return value.GetString();
    }
}
