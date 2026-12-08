using Pace.Application.Athletes;
using Pace.Application.Athletes.UpdateAthlete;
using Pace.Application.Common;
using Pace.Domain.Athletes;
namespace Pace.UnitTests.Athletes;
public sealed class UpdateAthleteHandlerTests
{
    [Fact]
    public async Task Field_validation_precedes_revision_and_missing_profile_precedes_both()
    {
        var ct=TestContext.Current.CancellationToken;var repo=new CreateAthleteHandlerTests.Repository();
        var handler=new UpdateAthleteHandler(new CreateAthleteHandlerTests.Resolver(Result<Guid>.Success(Guid.NewGuid())),repo,new UpdateAthleteValidator(),TimeProvider.System);
        var invalid=new UpdateAthleteCommand(default,FieldChange<string>.Specified(null),default,default,default,new(RevisionState.Missing));
        Assert.Equal("athlete_not_found",(await handler.HandleAsync(invalid,ct)).Error?.Code);
        repo.Profile=Athlete.CreateProfile(Guid.NewGuid(),"runner","Runner",180m,75m,DistanceUnit.Kilometers,DateTime.UtcNow);
        Assert.Equal("validation_error",(await handler.HandleAsync(invalid,ct)).Error?.Code);
        var valid=invalid with{DisplayName=FieldChange<string>.Specified("Changed")};
        Assert.Equal("precondition_required",(await handler.HandleAsync(valid,ct)).Error?.Code);Assert.Equal(0,repo.Writes);
        var updated=await handler.HandleAsync(valid with{Revision=new(RevisionState.Exact,repo.Profile.Version)},ct);
        Assert.True(updated.IsSuccess);Assert.Equal(1,repo.Writes);Assert.Equal(180m,updated.Value.HeightCm);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>handler.HandleAsync(valid,new CancellationToken(true)));
    }
}
