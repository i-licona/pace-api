namespace Pace.Domain.Athletes;

public sealed record PhysicalMeasurements
{
    public decimal? HeightCm { get; }
    public decimal? WeightKg { get; }
    public PhysicalMeasurements(decimal? heightCm, decimal? weightKg)
    {
        if (!ValidHeight(heightCm) || !ValidWeight(weightKg)) throw new ArgumentException("Invalid physical measurements.");
        HeightCm = heightCm; WeightKg = weightKg;
    }
    public static bool ValidHeight(decimal? value) => Valid(value, 80m, 250m);
    public static bool ValidWeight(decimal? value) => Valid(value, 20m, 350m);
    private static bool Valid(decimal? value, decimal min, decimal max) => value is null ||
        (value >= min && value <= max && ((decimal.GetBits(value.Value)[3] >> 16) & 0xff) <= 2);
}
