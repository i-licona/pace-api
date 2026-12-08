using System.Text.Json;
using System.Text.Json.Serialization;
using Pace.Application.Athletes;
using Pace.Application.Athletes.UpdateAthlete;
namespace Pace.Api.Contracts.Athletes;

[JsonConverter(typeof(UpdateAthleteRequestConverter))]
public sealed record UpdateAthleteRequest(OptionalField<string> Username, OptionalField<string> DisplayName,
    OptionalField<decimal?> HeightCm, OptionalField<decimal?> WeightKg, OptionalField<string> PreferredDistanceUnit)
{
    public static ValueTask<UpdateAthleteRequest> BindAsync(HttpContext context) => AthleteRequestBody.ReadAsync<UpdateAthleteRequest>(context);

    public UpdateAthleteCommand ToCommand(RevisionCondition revision) => new(new(Username.IsSpecified, Username.Value),
        new(DisplayName.IsSpecified, DisplayName.Value), new(HeightCm.IsSpecified, HeightCm.Value),
        new(WeightKg.IsSpecified, WeightKg.Value), new(PreferredDistanceUnit.IsSpecified, PreferredDistanceUnit.Value), revision);
}
public sealed class UpdateAthleteRequestConverter : JsonConverter<UpdateAthleteRequest>
{
    public override bool HandleNull => true;
    public override UpdateAthleteRequest Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var f = AthleteJson.ReadObject(ref reader);
        return new(AthleteJson.Field<string>(f,"username",options),AthleteJson.Field<string>(f,"displayName",options),
            AthleteJson.Field<decimal?>(f,"heightCm",options),AthleteJson.Field<decimal?>(f,"weightKg",options),AthleteJson.Field<string>(f,"preferredDistanceUnit",options));
    }
    public override void Write(Utf8JsonWriter writer, UpdateAthleteRequest value, JsonSerializerOptions options) => throw new NotSupportedException("Input-only contract.");
}
