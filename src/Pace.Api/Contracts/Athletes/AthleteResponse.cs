using Pace.Application.Athletes;
namespace Pace.Api.Contracts.Athletes;

public sealed record AthleteResponse(Guid Id, string Username, string DisplayName, decimal? HeightCm, decimal? WeightKg,
    string PreferredDistanceUnit, DateTime CreatedAtUtc, DateTime UpdatedAtUtc)
{
    public static AthleteResponse From(AthleteDto athlete) => new(athlete.Id, athlete.Username, athlete.DisplayName,
        athlete.HeightCm, athlete.WeightKg, athlete.PreferredDistanceUnit, athlete.CreatedAtUtc, athlete.UpdatedAtUtc);
}
