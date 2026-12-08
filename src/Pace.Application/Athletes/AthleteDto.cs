using Pace.Domain.Athletes;
namespace Pace.Application.Athletes;

public sealed record AthleteDto(Guid Id, string Username, string DisplayName, decimal? HeightCm, decimal? WeightKg,
    string PreferredDistanceUnit, DateTime CreatedAtUtc, DateTime UpdatedAtUtc, Guid Version)
{
    public static AthleteDto From(Athlete athlete) => new(athlete.Id, athlete.Username.Value, athlete.DisplayName.Value,
        athlete.HeightCm, athlete.WeightKg, athlete.PreferredDistanceUnit.ToString(), athlete.CreatedAtUtc, athlete.UpdatedAtUtc, athlete.Version);
}
