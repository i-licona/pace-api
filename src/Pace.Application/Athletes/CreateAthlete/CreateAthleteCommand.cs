namespace Pace.Application.Athletes.CreateAthlete;

public sealed record CreateAthleteCommand(string? Username, string? DisplayName, decimal? HeightCm = null,
    decimal? WeightKg = null, FieldChange<string> PreferredDistanceUnit = default);
