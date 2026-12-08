using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Athletes;
namespace Pace.UnitTests.Athletes;

public sealed class CurrentAthleteResolverTests
{
    [Fact]
    public async Task Resolves_trusted_ids_and_propagates_missing_profile_and_identity_errors()
    {
        var ct=TestContext.Current.CancellationToken;var id=Guid.NewGuid();var repo=new CreateAthleteHandlerTests.Repository();
        var resolver=new CurrentAthleteResolver(new CreateAthleteHandlerTests.Resolver(Result<Guid>.Success(id)),repo);
        Assert.Equal("athlete_not_found",(await resolver.ResolveAsync(ct)).Error?.Code);
        repo.Profile=Athlete.CreateProfile(id,"runner","Runner",null,null,DistanceUnit.Kilometers,DateTime.UtcNow);
        var result=await resolver.ResolveAsync(ct);Assert.Equal(id,result.Value.IdentityId);Assert.Equal(repo.Profile.Id,result.Value.AthleteId);
        foreach(var error in new[]{new ApplicationError(ErrorKind.Forbidden,"identity_disabled"),new ApplicationError(ErrorKind.Conflict,"identity_registration_required"),new ApplicationError(ErrorKind.Unavailable,"service_unavailable")})
            Assert.Same(error,(await new CurrentAthleteResolver(new CreateAthleteHandlerTests.Resolver(Result<Guid>.Failure(error)),repo).ResolveAsync(ct)).Error);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>resolver.ResolveAsync(new CancellationToken(true)));
    }
}
