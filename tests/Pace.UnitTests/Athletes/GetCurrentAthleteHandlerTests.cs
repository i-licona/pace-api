using Pace.Application.Athletes.GetCurrentAthlete;
using Pace.Application.Common;
namespace Pace.UnitTests.Athletes;

public sealed class GetCurrentAthleteHandlerTests
{
    [Fact]
    public async Task Missing_profile_is_not_created_and_eligibility_errors_propagate()
    {
        var ct=TestContext.Current.CancellationToken;var repo=new CreateAthleteHandlerTests.Repository();
        var handler=new GetCurrentAthleteHandler(new CreateAthleteHandlerTests.Resolver(Result<Guid>.Success(Guid.NewGuid())),repo);
        Assert.Equal("athlete_not_found",(await handler.HandleAsync(new(),ct)).Error?.Code);Assert.Equal(0,repo.Writes);
        var error=new ApplicationError(ErrorKind.Forbidden,"identity_disabled");
        var disabled=new GetCurrentAthleteHandler(new CreateAthleteHandlerTests.Resolver(Result<Guid>.Failure(error)),repo);
        Assert.Same(error,(await disabled.HandleAsync(new(),ct)).Error);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>handler.HandleAsync(new(),new CancellationToken(true)));
    }
}
