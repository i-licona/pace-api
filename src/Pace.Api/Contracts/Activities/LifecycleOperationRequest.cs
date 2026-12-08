using System.Text.Json;
using System.Text.Json.Serialization;
namespace Pace.Api.Contracts.Activities;

[JsonConverter(typeof(LifecycleOperationRequestConverter))]
public sealed record LifecycleOperationRequest(Guid? OperationId,long? SequenceNumber,string? OccurredAtUtc)
{
    public static ValueTask<LifecycleOperationRequest> BindAsync(HttpContext context)=>ActivityRequestBody.ReadAsync<LifecycleOperationRequest>(context);
    public DateTimeOffset? Occurrence()=>ActivityTimestampParser.Parse(OccurredAtUtc);
}
public sealed class LifecycleOperationRequestConverter:JsonConverter<LifecycleOperationRequest>
{
    public override bool HandleNull=>true;
    public override LifecycleOperationRequest Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
    {
        var fields=ActivityRequestBody.Object(ref reader,false);
        return new(ActivityRequestBody.Uuid(fields,"operationId"),ActivityRequestBody.Sequence(fields),ActivityRequestBody.Time(fields,"occurredAtUtc"));
    }
    public override void Write(Utf8JsonWriter writer,LifecycleOperationRequest value,JsonSerializerOptions options)=>throw new NotSupportedException("Input-only contract.");
}
