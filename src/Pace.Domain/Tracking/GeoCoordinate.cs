namespace Pace.Domain.Tracking;

public readonly record struct GeoCoordinate
{
    public double Latitude { get; }
    public double Longitude { get; }
    public GeoCoordinate(double latitude, double longitude)
    {
        if (!double.IsFinite(latitude) || latitude is < -90 or > 90)
            throw new TrackRuleException(TrackRule.Coordinates, "latitude");
        if (!double.IsFinite(longitude) || longitude is < -180 or > 180)
            throw new TrackRuleException(TrackRule.Coordinates, "longitude");
        Latitude = latitude == 0 ? 0 : latitude;
        Longitude = longitude == 0 ? 0 : longitude;
    }
}
