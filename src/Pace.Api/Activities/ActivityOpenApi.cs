using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Text.Json.Nodes;
using Pace.Api.Contracts.Activities;
namespace Pace.Api.Activities;

internal static class ActivityOpenApi
{
    private static OpenApiSchema Text(string? format=null,bool nullable=false)=>new(){Type=JsonSchemaType.String|(nullable?JsonSchemaType.Null:0),Format=format};
    private static OpenApiSchema Time(bool nullable=false)=>new(){Type=JsonSchemaType.String|(nullable?JsonSchemaType.Null:0),Format="date-time",Description="Explicit offset/Z; normalized UTC. Microsecond-representable instants, seventh fractional digit only zero; invalid semantic input422, wrong JSON type400."};
    private static OpenApiSchema Number(long minimum)=>new(){Type=JsonSchemaType.Integer,Format="int64",Minimum=minimum.ToString(System.Globalization.CultureInfo.InvariantCulture)};
    private static OpenApiSchema Status()=>new(){Type=JsonSchemaType.String,Enum=new List<JsonNode>{JsonValue.Create("InProgress")!,JsonValue.Create("Paused")!,JsonValue.Create("Processing")!,JsonValue.Create("Completed")!,JsonValue.Create("Discarded")!}};
    public static void Configure(OpenApiOptions options)
    {
        options.AddSchemaTransformer((schema,context,ct)=>
        {
            var type=context.JsonTypeInfo.Type;
            if(type==typeof(StartActivityRequest)||type==typeof(LifecycleOperationRequest))
            {
                var start=type==typeof(StartActivityRequest);schema.Type=JsonSchemaType.Object;schema.AdditionalPropertiesAllowed=false;
                schema.Properties=new Dictionary<string,IOpenApiSchema>{{"operationId",Text("uuid")},{"sequenceNumber",Number(1)}};
                schema.Properties[start?"startedAtUtc":"occurredAtUtc"]=Time();
                if(start)
                {
                    schema.Properties["activityId"]=Text("uuid");
                    ((OpenApiSchema)schema.Properties["sequenceNumber"]).Enum=[JsonValue.Create(1)!];
                }
                schema.Required=schema.Properties.Keys.ToHashSet(StringComparer.Ordinal);
                schema.Description="Only known unique JSON members; required semantic null/missing values422. operationId is retry identity; no mandatory Idempotency-Key or If-Match. A new start requires sequence1 only after accepted-receipt lookup.";
            }
            if(type==typeof(ActivityResponse))
            {
                schema.Type=JsonSchemaType.Object;schema.AdditionalPropertiesAllowed=false;
                schema.Properties=new Dictionary<string,IOpenApiSchema>
                {
                    ["id"]=Text("uuid"),["status"]=Status(),["startedAtUtc"]=Time(),["finishedAtUtc"]=Time(true),
                    ["elapsedTimeSeconds"]=Number(0),["movingTimeSeconds"]=Number(0),["totalPausedSeconds"]=Number(0),
                    ["createdAtUtc"]=Time(),["updatedAtUtc"]=Time(),["lastSequenceNumber"]=Number(1),["calculatedAtUtc"]=Time(),
                    ["processingPending"]=new OpenApiSchema{Type=JsonSchemaType.Boolean,Description="True for Processing; no job has been claimed or scheduled."}
                };
                schema.Required=schema.Properties.Keys.ToHashSet(StringComparer.Ordinal);
            }
            if(type==typeof(ActivityHistoryResponse))
            {
                schema.AdditionalPropertiesAllowed=false;schema.Required=new HashSet<string>{"items","nextCursor","hasMore"};
                if(schema.Properties?.TryGetValue("nextCursor",out var cursor)==true&&cursor is OpenApiSchema actual){actual.Type=JsonSchemaType.String|JsonSchemaType.Null;actual.MaxLength=4096;}
                if(schema.Properties?.TryGetValue("items",out var items)==true&&items is OpenApiSchema array)array.MaxItems=100;
            }
            return Task.CompletedTask;
        });
        options.AddDocumentTransformer((document,context,ct)=>
        {
            foreach(var path in document.Paths.Where(p=>p.Key.StartsWith("/api/v1/activities",StringComparison.Ordinal)))
            foreach(var pair in path.Value.Operations!)
            {
                var operation=pair.Value;var mutation=operation.OperationId is "StartActivity" or "PauseActivity" or "ResumeActivity" or "FinishActivity" or "DiscardActivity";
                if(operation.OperationId=="StartActivity")
                    operation.Description="Only InProgress/Paused occupy the active slot; Processing, Completed and Discarded do not block a new run. Exact accepted replay is resolved before active-slot checks.";
                if(operation.OperationId=="FinishActivity")
                    operation.Description="Finish freezes this run in Processing and releases its active slot; no job or completion is fabricated. Original accepted Finish replay remains202 while a newer run is active.";
                operation.Security=[new OpenApiSecurityRequirement{[new OpenApiSecuritySchemeReference("Bearer",document)]=[]}];
                if(operation.OperationId=="GetActivityHistory")
                {
                    operation.Parameters=[
                        Parameter("limit",new OpenApiSchema{Type=JsonSchemaType.Integer,Minimum="1",Maximum="100",Default=JsonValue.Create(20)}),
                        Parameter("cursor",new OpenApiSchema{Type=JsonSchemaType.String,MaxLength=4096,Description="Opaque owner/filter-bound cursor. Raw oversized400; invalid protected token422; page size may change; no expiry."}),
                        Parameter("status",Status()),Parameter("startedFrom",Time()),Parameter("startedTo",Time())];
                }
                operation.Responses??=new OpenApiResponses();
                operation.Responses["default"]=new OpenApiResponse{Description="Applicable ordinary status uses centralized Problem Details; routing preserves Allow on405.",Content=new Dictionary<string,OpenApiMediaType>{{"application/problem+json",new OpenApiMediaType{Schema=new OpenApiSchemaReference("ProblemDetails",document)}}}};
                foreach(var response in operation.Responses)
                {
                    if(response.Value is not OpenApiResponse actual)continue;
                    actual.Headers??=new Dictionary<string,IOpenApiHeader>();actual.Headers["Cache-Control"]=Header("no-store");
                    if(mutation&&response.Key is "200" or "201" or "202")actual.Headers["Idempotency-Replayed"]=Header("false for new acceptance; true for the original immutable historical outcome. Reconcile current state using GET.");
                    if((operation.OperationId is "StartActivity" or "FinishActivity")&&(response.Key is "200" or "201" or "202"))actual.Headers["Location"]=Header("/api/v1/activities/{id}");
                    if(response.Key is "401" or "403")actual.Headers["WWW-Authenticate"]=Header("Bearer challenge required on401; conditional on403.",response.Key=="401");
                    if(response.Key=="429")actual.Headers["Retry-After"]=Header("Delta seconds when supplied by the limiter lease.",false);
                    if(response.Key=="default")actual.Headers["Allow"]=Header("Routing-supplied methods on405.",false);
                }
            }
            return Task.CompletedTask;
        });
    }
    private static OpenApiParameter Parameter(string name,OpenApiSchema schema)=>new(){Name=name,In=ParameterLocation.Query,Schema=schema};
    private static OpenApiHeader Header(string description,bool required=true)=>new(){Description=description,Required=required,Schema=Text()};
}
