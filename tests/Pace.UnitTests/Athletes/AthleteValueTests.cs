using Pace.Domain.Athletes;
namespace Pace.UnitTests.Athletes;

public sealed class AthleteValueTests
{
    [Fact]
    public void Username_normalizes_ascii_and_has_value_equality()
    {
        Assert.Equal(new Username("Runner.123"), new Username("runner.123"));
        Assert.Equal("abc", new Username("ABC").Value);
        Assert.Equal(24, new Username(new string('a', 24)).Value.Length);
    }
    [Theory]
    [InlineData("")][InlineData("ab")][InlineData("1abc")][InlineData(" abc")][InlineData("abc ")]
    [InlineData("José")][InlineData("ADMIN")][InlineData("administrator")][InlineData("support")]
    [InlineData("pace")][InlineData("system")][InlineData("official")][InlineData("root")]
    [InlineData("abcdefghijklmnopqrstuvwxy")][InlineData("a-b")]
    public void Invalid_username_is_rejected(string value) => Assert.Throws<ArgumentException>(() => new Username(value));
    [Fact]
    public void Name_trims_before_counting_unicode_scalars_and_preserves_internal_spaces()
    {
        Assert.Equal("José  🏃", new DisplayName("\u2003 José  🏃 \u2003").Value);
        Assert.Equal(new string('a',60), new DisplayName(" " + new string('a',60) + " ").Value);
        Assert.Equal(string.Concat(Enumerable.Repeat("🏃",60)), new DisplayName(string.Concat(Enumerable.Repeat("🏃",60))).Value);
        Assert.Throws<ArgumentException>(()=>new DisplayName(new string('a',61)));
        Assert.Throws<ArgumentException>(()=>new DisplayName(string.Concat(Enumerable.Repeat("🏃",61))));
    }
    [Theory][InlineData("")][InlineData(" a ")][InlineData("ab\u0001cd")]
    public void Invalid_name_is_rejected(string value) => Assert.Throws<ArgumentException>(() => new DisplayName(value));
    [Fact]
    public void Measurement_ranges_and_encoded_scale_are_exact()
    {
        _ = new PhysicalMeasurements(null,null); _ = new PhysicalMeasurements(80m,20m); _ = new PhysicalMeasurements(250m,350m);
        _ = new PhysicalMeasurements(82.50m,70.25m);
        Assert.Throws<ArgumentException>(() => new PhysicalMeasurements(82.500m, null));
        Assert.Throws<ArgumentException>(() => new PhysicalMeasurements(null, 70.000m));
        Assert.Throws<ArgumentException>(() => new PhysicalMeasurements(79.99m, null));
        Assert.Throws<ArgumentException>(() => new PhysicalMeasurements(null, 350.01m));
        Assert.Throws<ArgumentException>(() => new PhysicalMeasurements(null, 19.99m));
        Assert.Throws<ArgumentException>(() => new PhysicalMeasurements(250.01m, null));
    }
    [Fact]
    public void Creation_assigns_nonempty_keys_and_utc_initial_revision()
    {
        var owner=Guid.NewGuid(); var now=new DateTime(2026,11,28,12,0,0,DateTimeKind.Utc);
        var athlete=Athlete.CreateProfile(owner,"RUNNER","Runner",null,null,DistanceUnit.Kilometers,now);
        Assert.NotEqual(Guid.Empty,athlete.Id); Assert.NotEqual(Guid.Empty,athlete.Version);
        Assert.Equal(owner,athlete.IdentityId); Assert.Equal(now,athlete.CreatedAtUtc); Assert.Equal(now,athlete.UpdatedAtUtc);
        Assert.Throws<ArgumentException>(()=>Athlete.CreateProfile(Guid.Empty,"runner","Runner",null,null,DistanceUnit.Kilometers,now));
        Assert.Throws<ArgumentException>(()=>Athlete.CreateProfile(owner,"runner","Runner",null,null,(DistanceUnit)99,now));
    }
}
