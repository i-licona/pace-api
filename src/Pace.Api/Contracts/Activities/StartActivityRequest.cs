using System.Text.Json;
using System.Text.Json.Serialization;
using Pace.Application.Activities.StartActivity;
namespace Pace.Api.Contracts.Activities;

[JsonConverter(typeof(StartActivityRequestConverter))]
public sealed record StartActivityRequest(Guid? ActivityId,Guid? OperationId,long? SequenceNumber,string? StartedAtUtc)
{
    public static ValueTask<StartActivityRequest> BindAsync(HttpContext context)=>ActivityRequestBody.ReadAsync<StartActivityRequest>(context);
    public StartActivityCommand ToCommand()=>new(ActivityId,OperationId,SequenceNumber,ActivityTimestampParser.Parse(StartedAtUtc));
}
public sealed class StartActivityRequestConverter:JsonConverter<StartActivityRequest>
{
    public override bool HandleNull=>true;
    public override StartActivityRequest Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
    {
        var fields=ActivityRequestBody.Object(ref reader,true);
        return new(ActivityRequestBody.Uuid(fields,"activityId"),ActivityRequestBody.Uuid(fields,"operationId"),ActivityRequestBody.Sequence(fields),ActivityRequestBody.Time(fields,"startedAtUtc"));
    }
    public override void Write(Utf8JsonWriter writer,StartActivityRequest value,JsonSerializerOptions options)=>throw new NotSupportedException("Input-only contract.");
}
