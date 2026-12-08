using Pace.Domain.Athletes;
namespace Pace.UnitTests.Athletes;
public sealed class AthleteUpdateTests
{
    [Fact]
    public void Validates_complete_candidate_before_mutation_and_changes_revision_once()
    {
        var now=new DateTime(2026,11,28,12,0,0,DateTimeKind.Utc);var athlete=Athlete.CreateProfile(Guid.NewGuid(),"runner","Runner",180m,75m,DistanceUnit.Kilometers,now);
        var version=athlete.Version;var id=athlete.Id;var owner=athlete.IdentityId;
        Assert.Throws<ArgumentException>(()=>athlete.ApplyProfileChanges("other","Other",180m,500m,DistanceUnit.Miles,now.AddMinutes(1)));
        Assert.Equal("runner",athlete.Username.Value);Assert.Equal(version,athlete.Version);Assert.Equal(now,athlete.UpdatedAtUtc);
        Assert.False(athlete.ApplyProfileChanges("RUNNER"," Runner ",180m,75m,DistanceUnit.Kilometers,now.AddMinutes(1)));Assert.Equal(version,athlete.Version);
        Assert.True(athlete.ApplyProfileChanges("other","Other",null,80m,DistanceUnit.Miles,now.AddMinutes(1)));Assert.NotEqual(version,athlete.Version);
        Assert.Equal(id,athlete.Id);Assert.Equal(owner,athlete.IdentityId);Assert.Equal(now,athlete.CreatedAtUtc);Assert.Equal(now.AddMinutes(1),athlete.UpdatedAtUtc);
    }
}
