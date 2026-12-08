using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Pace.Api.Contracts.Tracking;
namespace Pace.Api.Tracking;

internal static class TrackingOpenApi
{
    private static OpenApiSchema Text(string? format = null, bool nullable = false) => new() { Type = JsonSchemaType.String | (nullable ? JsonSchemaType.Null : 0), Format = format };
    private static OpenApiSchema Integer(long minimum = 0) => new() { Type = JsonSchemaType.Integer, Format = "int64", Minimum = minimum.ToString(System.Globalization.CultureInfo.InvariantCulture) };
    private static OpenApiSchema Flag() => new() { Type = JsonSchemaType.Boolean };
    private static OpenApiSchema Number(string? minimum = null, string? maximum = null, bool nullable = false) => new() { Type = JsonSchemaType.Number | (nullable ? JsonSchemaType.Null : 0), Format = "double", Minimum = minimum, Maximum = maximum };
    private static OpenApiSchema Choice(params string[] values) => new() { Type = JsonSchemaType.String, Enum = values.Select(v => (JsonNode)JsonValue.Create(v)!).ToList() };
    private static OpenApiSchema Object(Dictionary<string, IOpenApiSchema> properties, params string[] required) => new() { Type = JsonSchemaType.Object, Properties = properties, AdditionalPropertiesAllowed = false, Required = (required.Length == 0 ? properties.Keys.AsEnumerable() : required).ToHashSet(StringComparer.Ordinal) };
    private static OpenApiHeader Header(string description, bool required = true) => new() { Description = description, Required = required, Schema = Text() };
    private static Dictionary<string, IOpenApiSchema> PointProperties() => new()
    {
        ["sequenceNumber"] = Integer(1), ["latitude"] = Number("-90", "90"), ["longitude"] = Number("-180", "180"),
        ["altitudeMeters"] = Number(nullable: true), ["accuracyMeters"] = Number("0", nullable: true),
        ["speedMetersPerSecond"] = Number("0", nullable: true),
        ["headingDegrees"] = new OpenApiSchema { Type = JsonSchemaType.Number | JsonSchemaType.Null, Format = "double", Minimum = "0", ExclusiveMaximum = "360" },
        ["recordedAtUtc"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "date-time", Description = "Explicit offset/Z, normalized UTC; microsecond precision, seventh fractional digit only zero. No rounding." }
    };
    public static void Configure(OpenApiOptions options)
    {
        var names = new Dictionary<Type, string>
        {
            [typeof(TrackPointRequest)] = "TrackPointInput", [typeof(TrackBatchResponse)] = "TrackBatchAcknowledgement",
            [typeof(CompleteTrackUploadResponse)] = "TrackUploadCompletion", [typeof(TrackClassificationReferenceResponse)] = "ClassificationReference",
            [typeof(TrackMissingRangeResponse)] = "SequenceRange", [typeof(TrackPointResponse)] = "TrackPoint",
            [typeof(TrackPageResponse)] = "TrackPointPage", [typeof(TrackSynchronizationStatusResponse)] = "TrackSyncStatus"
        };
        options.CreateSchemaReferenceId = info => names.TryGetValue(info.Type, out var name) ? name : OpenApiOptions.CreateDefaultSchemaReferenceId(info);
        options.AddDocumentTransformer((document, context, ct) =>
        {
            document.Components ??= new(); document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
            var schemas = document.Components.Schemas;
            IOpenApiSchema Ref(string name) => new OpenApiSchemaReference(name, document);
            OpenApiSchema Array(string name, int? maximum = null, int? minimum = null) => new() { Type = JsonSchemaType.Array, Items = Ref(name), MaxItems = maximum, MinItems = minimum };
            schemas["TrackPointInput"] = Object(PointProperties(), "sequenceNumber", "latitude", "longitude", "recordedAtUtc");
            schemas["UploadTrackBatchRequest"] = Object(new() { ["batchId"] = Text("uuid"), ["points"] = Array("TrackPointInput", 100, 1) });
            schemas["CompleteTrackUploadRequest"] = Object(new() { ["completionOperationId"] = Text("uuid"), ["expectedPointCount"] = Integer(), ["lastSequenceNumber"] = Integer() });
            schemas["TrackBatchAcknowledgement"] = Object(new() { ["activityId"] = Text("uuid"), ["batchId"] = Text("uuid"), ["acceptedPointCount"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Minimum = "1", Maximum = "100" }, ["status"] = Choice("Accepted"), ["alreadyProcessed"] = Flag() });
            schemas["TrackUploadCompletion"] = Object(new() { ["activityId"] = Text("uuid"), ["uploadStatus"] = Choice("Completed"), ["receivedPointCount"] = Integer(), ["completedAtUtc"] = Text("date-time") });
            schemas["ClassificationReference"] = Object(new() { ["startedAtUtc"] = Text("date-time"), ["finishedAtUtc"] = Text("date-time", true), ["toleranceSeconds"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Enum = [JsonValue.Create(5)!] }, ["isFinal"] = Flag() });
            schemas["SequenceRange"] = Object(new() { ["from"] = Integer(1), ["to"] = Integer(1) });
            var point = PointProperties(); point["timeClassification"] = Choice("PendingFinalInterval", "WithinFinalInterval", "OutsideFinalInterval"); schemas["TrackPoint"] = Object(point);
            schemas["TrackPointPage"] = Object(new() { ["activityId"] = Text("uuid"), ["items"] = Array("TrackPoint", 500), ["nextCursor"] = Text(nullable: true), ["hasMore"] = Flag(), ["classificationReference"] = Ref("ClassificationReference") });
            schemas["TrackSyncStatus"] = Object(new() { ["activityId"] = Text("uuid"), ["uploadStatus"] = Choice("Receiving", "Completed"), ["receivedPointCount"] = Integer(), ["highestReceivedSequence"] = Integer(), ["missingSequenceRanges"] = Array("SequenceRange", 100), ["missingRangesTruncated"] = Flag(), ["lastReceivedAtUtc"] = Text("date-time", true), ["completedAtUtc"] = Text("date-time", true), ["classificationReference"] = Ref("ClassificationReference") });
            schemas["ValidationFailure"] = Object(new() { ["field"] = Text(), ["code"] = Text(), ["message"] = Text() });
            var incomplete = Object(new() { ["errorCode"] = Choice("track_incomplete"), ["missingSequenceRanges"] = Array("SequenceRange", 100), ["missingRangesTruncated"] = Flag(), ["receivedPointCount"] = Integer(), ["highestReceivedSequence"] = Integer(), ["expectedPointCount"] = Integer(), ["lastSequenceNumber"] = Integer() }, "missingSequenceRanges", "missingRangesTruncated", "receivedPointCount", "highestReceivedSequence", "expectedPointCount", "lastSequenceNumber");
            incomplete.AdditionalPropertiesAllowed = true;
            schemas["TrackIncompleteProblemDetails"] = new OpenApiSchema { AllOf = [Ref("ProblemDetails"), incomplete] };
            var ids = new HashSet<string> { "UploadTrackBatch", "CompleteTrackUpload", "GetTrackSynchronizationStatus", "GetActivityTrack" };
            foreach (var path in document.Paths)
            foreach (var pair in path.Value.Operations!)
            {
                var operation = pair.Value; if (operation.OperationId is null || !ids.Contains(operation.OperationId)) continue;
                var mutation = operation.OperationId is "UploadTrackBatch" or "CompleteTrackUpload";
                operation.Description = operation.OperationId switch
                {
                    "UploadTrackBatch" => "Atomic private batch. Identical overlaps are recognized without reinsertion; exact accepted retries precede new-state checks.",
                    "CompleteTrackUpload" => "Processing-only exact1–N or explicit0/0 manifest. Freezes an immutable upload and final interval; leaves Activity Processing and schedules no job.",
                    "GetActivityTrack" => "Private ascending-sequence keyset pages. Completed data is stable; Receiving pages do not promise a cross-request snapshot. Time classification does not certify movement or accuracy.",
                    _ => "Bounded private progress; highest sequence is not final length. An untouched upload is logically Receiving without creating state."
                };
                operation.Parameters = [new OpenApiParameter { Name = "activityId", In = ParameterLocation.Path, Required = true, Schema = Text("uuid") }];
                if (operation.OperationId == "GetActivityTrack")
                {
                    operation.Parameters.Add(new OpenApiParameter { Name = "limit", In = ParameterLocation.Query, Schema = new OpenApiSchema { Type = JsonSchemaType.Integer, Minimum = "1", Maximum = "500", Default = JsonValue.Create(100) } });
                    operation.Parameters.Add(new OpenApiParameter { Name = "cursor", In = ParameterLocation.Query, Schema = new OpenApiSchema { Type = JsonSchemaType.String, MaxLength = 4096, Description = "Opaque owner/activity-bound position; UTF8 bytes capped4096. No expiry/page-size binding. Oversize400; malformed422." } });
                }
                operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }];
                operation.Responses ??= new();
                foreach (var status in new[] { "405", "422", "default" })
                    operation.Responses.TryAdd(status, new OpenApiResponse { Description = "Centralized Problem Details; applicable routing status preserves HTTP headers.", Content = new Dictionary<string, OpenApiMediaType> { ["application/problem+json"] = new() { Schema = Ref("ProblemDetails") } } });
                foreach (var response in operation.Responses)
                {
                    if (response.Value is not OpenApiResponse actual) continue;
                    actual.Headers ??= new Dictionary<string, IOpenApiHeader>(); actual.Headers["Cache-Control"] = Header("no-store");
                    if (mutation && response.Key == "200") actual.Headers["Idempotency-Replayed"] = Header("false for new acceptance; true for retained exact replay.");
                    if (response.Key is "401" or "403") actual.Headers["WWW-Authenticate"] = Header("Bearer challenge; conditional on403.", response.Key == "401");
                    if (response.Key == "429") actual.Headers["Retry-After"] = Header("Delta seconds when supplied by the limiter.", false);
                    if (response.Key is "405" or "default") actual.Headers["Allow"] = Header("Methods supplied by routing on405.", response.Key == "405");
                    if (response.Key == "409") actual.Content = new Dictionary<string, OpenApiMediaType> { ["application/problem+json"] = new() { Schema = new OpenApiSchema { AnyOf = [Ref("ProblemDetails"), Ref("TrackIncompleteProblemDetails")] } } };
                }
            }
            return Task.CompletedTask;
        });
    }
}
