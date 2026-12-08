using Pace.Domain.Tracking;

namespace Pace.UnitTests.Tracking;

public sealed class TrackPointTests
{
    [Theory]
    [InlineData(-90, -180)]
    [InlineData(90, 180)]
    [InlineData(19.4326077, -99.133208)]
    public void Coordinates_preserve_axis_and_precision(double latitude, double longitude)
    {
        var coordinate = new GeoCoordinate(latitude, longitude);
        Assert.Equal(latitude, coordinate.Latitude);
        Assert.Equal(longitude, coordinate.Longitude);
    }

    [Theory]
    [InlineData(90.0001, 0)]
    [InlineData(0, -180.0001)]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.PositiveInfinity)]
    public void Coordinates_reject_invalid_values(double latitude, double longitude) =>
        Assert.Throws<TrackRuleException>(() => new GeoCoordinate(latitude, longitude));

    [Theory]
    [InlineData(-1, 0, 0)]
    [InlineData(0, -1, 0)]
    [InlineData(0, 0, 360)]
    [InlineData(double.NaN, 0, 0)]
    public void Invalid_metadata_is_rejected(double accuracy, double speed, double heading) =>
        Assert.Throws<TrackRuleException>(() => new TrackPoint(Guid.NewGuid(), 1,
            new(0, 0), DateTimeOffset.Parse("2026-12-01T12:00:00Z"), -100, accuracy, speed, heading));

    [Fact]
    public void Equivalent_offsets_and_signed_zero_are_equal_without_rounding()
    {
        var id = Guid.NewGuid();
        var left = new TrackPoint(id, 1, new(-0.0, 0), DateTimeOffset.Parse("2026-12-01T12:00:00.123456Z"), -0.0, 0, 0, 0);
        var right = new TrackPoint(id, 1, new(0, -0.0), DateTimeOffset.Parse("2026-12-01T06:00:00.123456-06:00"), 0, -0.0, 0, 0);
        Assert.Equal(left, right);
        Assert.Equal(TimeSpan.Zero, left.RecordedAtUtc.Offset);
        Assert.Throws<TrackRuleException>(() => new TrackPoint(id, 1, new(0, 0), left.RecordedAtUtc.AddTicks(1)));
    }
}
