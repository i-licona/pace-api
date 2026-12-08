using Microsoft.OpenApi;
using Pace.Api.Activities;
using System.Text.Json.Nodes;
using Pace.Api.Contracts.Athletes;

namespace Pace.Api.Authentication;

public static class OpenApiSecurity
{
    public static IServiceCollection AddPaceOpenApi(this IServiceCollection services)
    {
        services.AddOpenApi("v1", options =>
        {
            ActivityOpenApi.Configure(options);
            Pace.Api.Tracking.TrackingOpenApi.Configure(options);
            options.AddSchemaTransformer((schema, context, cancellationToken) =>
            {
                if (context.JsonTypeInfo.Type == typeof(Microsoft.AspNetCore.Mvc.ProblemDetails))
                {
                    schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
                    schema.Required ??= new HashSet<string>();
                    foreach (var name in new[] { "type", "title", "status", "detail", "instance", "traceId", "errorCode" })
                    {
                        schema.Required.Add(name);
                        if (name is "traceId" or "errorCode") schema.Properties[name] = new OpenApiSchema { Type = JsonSchemaType.String };
                    }
                    schema.Properties["errors"] = new OpenApiSchema { Type = JsonSchemaType.Object, AdditionalProperties = new OpenApiSchema { Type = JsonSchemaType.Array, Items = new OpenApiSchema { Type = JsonSchemaType.String } } };
                    schema.Properties["validationErrors"] = new OpenApiSchema
                    {
                        Type = JsonSchemaType.Array,
                        Items = new OpenApiSchema
                        {
                            Type = JsonSchemaType.Object,
                            Properties = new Dictionary<string, IOpenApiSchema>
                            {
                                ["field"] = new OpenApiSchema { Type = JsonSchemaType.String },
                                ["code"] = new OpenApiSchema { Type = JsonSchemaType.String },
                                ["message"] = new OpenApiSchema { Type = JsonSchemaType.String }
                            },
                            Required = new HashSet<string> { "field", "code", "message" }
                        }
                    };
                }
                if (context.JsonTypeInfo.Type == typeof(AthleteResponse))
                {
                    schema.Type = JsonSchemaType.Object; schema.AdditionalPropertiesAllowed = false;
                    schema.Required = new HashSet<string> { "id", "username", "displayName", "heightCm", "weightKg", "preferredDistanceUnit", "createdAtUtc", "updatedAtUtc" };
                    schema.Properties = new Dictionary<string, IOpenApiSchema>
                    {
                        ["id"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" },
                        ["username"] = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 3, MaxLength = 24, Pattern = "^[a-z][a-z0-9_.]{2,23}$" },
                        ["displayName"] = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 2, MaxLength = 60 },
                        ["heightCm"] = Measurement("80", "250"), ["weightKg"] = Measurement("20", "350"),
                        ["preferredDistanceUnit"] = new OpenApiSchema { Type = JsonSchemaType.String, Enum = new List<JsonNode> { JsonValue.Create("Kilometers")!, JsonValue.Create("Miles")! } },
                        ["createdAtUtc"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "date-time", Description = "UTC timestamp." },
                        ["updatedAtUtc"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "date-time", Description = "UTC timestamp." }
                    };
                }
                if (context.JsonTypeInfo.Type == typeof(CreateAthleteRequest) || context.JsonTypeInfo.Type == typeof(UpdateAthleteRequest))
                {
                    var create = context.JsonTypeInfo.Type == typeof(CreateAthleteRequest);
                    schema.Type = JsonSchemaType.Object;
                    schema.AdditionalPropertiesAllowed = false;
                    schema.Required = create ? new HashSet<string> { "username", "displayName" } : [];
                    schema.MinProperties = create ? null : 1;
                    schema.Properties = new Dictionary<string, IOpenApiSchema>
                    {
                        ["username"] = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 3, MaxLength = 24, Pattern = "^[A-Za-z][A-Za-z0-9_.]{2,23}$", Description = "ASCII uppercase normalizes to lowercase; never trim; reserved names rejected422." },
                        ["displayName"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Trim outer Unicode whitespace before validating 2–60 Unicode scalars; no controls. Raw padded names may exceed60." },
                        ["heightCm"] = Measurement("80", "250"),
                        ["weightKg"] = Measurement("20", "350"),
                        ["preferredDistanceUnit"] = new OpenApiSchema { Type = JsonSchemaType.String, Enum = new List<JsonNode> { JsonValue.Create("Kilometers")!, JsonValue.Create("Miles")! }, Description = create ? "Omission defaults Kilometers; explicit null/unknown string422." : "Omission preserves; explicit null/unknown string422." }
                    };
                }
                return Task.CompletedTask;
            });
            options.AddDocumentTransformer((document, context, cancellationToken) =>
        {
            document.Components ??= new OpenApiComponents();
            if (document.Components.Schemas is { } schemas)
                foreach (var key in schemas.Keys.Where(k => k.StartsWith("OptionalField", StringComparison.Ordinal)).ToArray()) schemas.Remove(key);
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Provider-issued user access token; Authorization Code with PKCE is performed by the native client."
            };
            foreach (var path in document.Paths.Where(x => x.Key.StartsWith("/api/v1/identity/", StringComparison.Ordinal) || x.Key.StartsWith("/api/v1/athletes", StringComparison.Ordinal)))
            {
                foreach (var operation in path.Value.Operations!.Values)
                {
                    operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }];
                    var athlete = path.Key.StartsWith("/api/v1/athletes", StringComparison.Ordinal);
                    if (athlete && operation.OperationId == "UpdateAthlete")
                    {
                        operation.Parameters ??= [];
                        operation.Parameters.Add(new OpenApiParameter { Name = "If-Match", In = ParameterLocation.Header, Required = true,
                            Schema = new OpenApiSchema { Type = JsonSchemaType.String }, Description = "One exact current strong ETag. Missing428; empty/malformed/list/wildcard400; weak/nonmatching412." });
                    }
                    foreach (var response in operation.Responses!)
                    {
                        if (athlete && response.Value is OpenApiResponse profileResponse)
                        {
                            profileResponse.Headers ??= new Dictionary<string, IOpenApiHeader>();
                            profileResponse.Headers["Cache-Control"] = new OpenApiHeader { Description = "no-store", Required = true, Schema = new OpenApiSchema { Type = JsonSchemaType.String } };
                            if (response.Key is "200" or "201")
                                profileResponse.Headers["ETag"] = new OpenApiHeader { Required = true, Description = "Strong opaque quoted athlete-<lowercase Guid N> revision.", Schema = new OpenApiSchema { Type = JsonSchemaType.String } };
                            if (response.Key == "201")
                                profileResponse.Headers["Location"] = new OpenApiHeader { Required = true, Description = "/api/v1/athletes/me", Schema = new OpenApiSchema { Type = JsonSchemaType.String } };
                        }
                        if (response.Key is "401" or "403" or "429")
                        {
                            if (response.Value is not OpenApiResponse actual) continue;
                            actual.Headers ??= new Dictionary<string, IOpenApiHeader>();
                            actual.Headers[response.Key == "429" ? "Retry-After" : "WWW-Authenticate"] = new OpenApiHeader
                            {
                                Description = response.Key == "429" ? "Delta seconds when provided by the limiter." : "Bearer challenge; required for 401, conditional for insufficient scope on 403.",
                                Required = response.Key == "401",
                                Schema = new OpenApiSchema { Type = JsonSchemaType.String }
                            };
                        }
                    }
                }
            }
            return Task.CompletedTask;
        });
        });
        return services;
    }
    private static OpenApiSchema Measurement(string min, string max) => new()
    {
        Type = JsonSchemaType.Number | JsonSchemaType.Null, Minimum = min, Maximum = max,
        Description = "Optional; null clears on patch. Maximum encoded decimal scale2; reject82.500 without rounding. Wrong JSON types400, semantic failures422."
    };

}
