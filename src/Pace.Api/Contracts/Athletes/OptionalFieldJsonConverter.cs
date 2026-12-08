using System.Text.Json;
using System.Text.Json.Serialization;
namespace Pace.Api.Contracts.Athletes;

public sealed class OptionalFieldJsonConverter : JsonConverterFactory
{
    public override bool CanConvert(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(OptionalField<>);
    public override JsonConverter CreateConverter(Type type, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(Converter<>).MakeGenericType(type.GetGenericArguments()))!;
    private sealed class Converter<T> : JsonConverter<OptionalField<T>>
    {
        public override bool HandleNull => true;
        public override OptionalField<T> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => new(true, JsonSerializer.Deserialize<T>(ref reader, options));
        public override void Write(Utf8JsonWriter writer, OptionalField<T> value, JsonSerializerOptions options) => JsonSerializer.Serialize(writer, value.Value, options);
    }
}

internal static class AthleteJson
{
    public static Dictionary<string, JsonElement> ReadObject(ref Utf8JsonReader reader)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new JsonException("Expected a profile object.");
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (p.Name is not ("username" or "displayName" or "heightCm" or "weightKg" or "preferredDistanceUnit") || !fields.TryAdd(p.Name, p.Value.Clone()))
                throw new JsonException("Unknown or duplicate profile field.");
        }
        return fields;
    }
    public static OptionalField<T> Field<T>(Dictionary<string, JsonElement> fields, string name, JsonSerializerOptions options)
    {
        if (!fields.TryGetValue(name, out var value)) return default;
        if (value.ValueKind != JsonValueKind.Null &&
            ((typeof(T) == typeof(string) && value.ValueKind != JsonValueKind.String) ||
             (typeof(T) == typeof(decimal?) && value.ValueKind != JsonValueKind.Number)))
            throw new JsonException("Incorrect profile field type.");
        return value.Deserialize<OptionalField<T>>(options);
    }
}
