using System.Text.Json.Serialization;
namespace Pace.Api.Contracts.Athletes;

[JsonConverter(typeof(OptionalFieldJsonConverter))]
public readonly record struct OptionalField<T>(bool IsSpecified, T? Value);
