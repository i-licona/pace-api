namespace Pace.Application.Athletes.UpdateAthlete;

public sealed record UpdateAthleteCommand(FieldChange<string> Username, FieldChange<string> DisplayName,
    FieldChange<decimal?> HeightCm, FieldChange<decimal?> WeightKg, FieldChange<string> PreferredDistanceUnit,
    RevisionCondition Revision);
