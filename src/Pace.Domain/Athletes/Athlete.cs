namespace Pace.Domain.Athletes;

public sealed class Athlete
{
    private Athlete() { }
    public Guid Id { get; private set; }
    public Guid IdentityId { get; private set; }
    public Username Username { get; private set; } = null!;
    public DisplayName DisplayName { get; private set; } = null!;
    public decimal? HeightCm { get; private set; }
    public decimal? WeightKg { get; private set; }
    public DistanceUnit PreferredDistanceUnit { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public Guid Version { get; private set; }

    public static Athlete CreateProfile(Guid owner, string username, string displayName, decimal? heightCm,
        decimal? weightKg, DistanceUnit unit, DateTime now)
    {
        if (owner == Guid.Empty || now.Kind != DateTimeKind.Utc || !Enum.IsDefined(unit))
            throw new ArgumentException("Invalid profile creation state.");
        var name = new Username(username); var display = new DisplayName(displayName);
        var measurements = new PhysicalMeasurements(heightCm, weightKg);
        return new Athlete { Id = Guid.NewGuid(), IdentityId = owner, Username = name, DisplayName = display,
            HeightCm = measurements.HeightCm, WeightKg = measurements.WeightKg, PreferredDistanceUnit = unit,
            CreatedAtUtc = now, UpdatedAtUtc = now, Version = Guid.NewGuid() };
    }
    public bool ApplyProfileChanges(string username, string displayName, decimal? heightCm, decimal? weightKg,
        DistanceUnit unit, DateTime now)
    {
        var name = new Username(username); var display = new DisplayName(displayName);
        var measurements = new PhysicalMeasurements(heightCm, weightKg);
        if (!Enum.IsDefined(unit) || now.Kind != DateTimeKind.Utc || now < UpdatedAtUtc)
            throw new ArgumentException("Invalid profile update state.");
        if (Username == name && DisplayName == display && HeightCm == measurements.HeightCm && WeightKg == measurements.WeightKg && PreferredDistanceUnit == unit) return false;
        Username = name; DisplayName = display; HeightCm = measurements.HeightCm; WeightKg = measurements.WeightKg;
        PreferredDistanceUnit = unit; UpdatedAtUtc = now; Version = Guid.NewGuid();
        return true;
    }

}
