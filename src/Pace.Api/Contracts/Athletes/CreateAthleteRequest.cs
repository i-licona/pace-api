using System.Text.Json;
using System.Text.Json.Serialization;
using Pace.Application.Athletes;
using Pace.Application.Athletes.CreateAthlete;
namespace Pace.Api.Contracts.Athletes;

[JsonConverter(typeof(CreateAthleteRequestConverter))]
public sealed record CreateAthleteRequest(string? Username, string? DisplayName, decimal? HeightCm,
    decimal? WeightKg, OptionalField<string> PreferredDistanceUnit)
{
    public static ValueTask<CreateAthleteRequest> BindAsync(HttpContext context) => AthleteRequestBody.ReadAsync<CreateAthleteRequest>(context);

    public CreateAthleteCommand ToCommand() => new(Username, DisplayName, HeightCm, WeightKg,
        new FieldChange<string>(PreferredDistanceUnit.IsSpecified, PreferredDistanceUnit.Value));
}
public sealed class CreateAthleteRequestConverter : JsonConverter<CreateAthleteRequest>
{
    public override bool HandleNull => true;
    public override CreateAthleteRequest Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var f = AthleteJson.ReadObject(ref reader);
        return new(AthleteJson.Field<string>(f,"username",options).Value, AthleteJson.Field<string>(f,"displayName",options).Value,
            AthleteJson.Field<decimal?>(f,"heightCm",options).Value, AthleteJson.Field<decimal?>(f,"weightKg",options).Value,
            AthleteJson.Field<string>(f,"preferredDistanceUnit",options));
    }
    public override void Write(Utf8JsonWriter writer, CreateAthleteRequest value, JsonSerializerOptions options) => throw new NotSupportedException("Input-only contract.");
}
