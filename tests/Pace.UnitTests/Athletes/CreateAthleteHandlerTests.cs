using Pace.Application.Athletes;
using Pace.Application.Athletes.CreateAthlete;
using Pace.Application.Common;
using Pace.Application.Identity;
using Pace.Domain.Athletes;
namespace Pace.UnitTests.Athletes;

public sealed class CreateAthleteHandlerTests
{
    internal sealed class Resolver(Result<Guid> result) : ICurrentIdentityResolver
    {
        public Task<Result<Guid>> ResolveAsync(CancellationToken ct) { ct.ThrowIfCancellationRequested();return Task.FromResult(result); }
    }
    internal sealed class Repository : IAthleteRepository
    {
        public Athlete? Profile { get; set; }
        public bool Taken { get; set; }
        public int Writes { get; private set; }
        public Task<Result<Athlete?>> FindByOwnerAsync(Guid owner,CancellationToken ct) => Task.FromResult(Result<Athlete?>.Success(Profile));
        public Task<Result<bool>> IsUsernameTakenAsync(string username,Guid? excludingId,CancellationToken ct) => Task.FromResult(Result<bool>.Success(Taken));
        public Task<Result<Athlete>> SaveChangesAsync(Athlete candidate,Guid original,bool changed,CancellationToken ct) { if(changed) Writes++; Profile=candidate; return Task.FromResult(Result<Athlete>.Success(candidate)); }
        public Task<Result<Athlete>> CreateAsync(Athlete athlete,CancellationToken ct) { Writes++;Profile=athlete;return Task.FromResult(Result<Athlete>.Success(athlete)); }
    }
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow()=>new(2026,11,28,12,0,0,TimeSpan.Zero); }
    [Fact]
    public async Task Validates_before_storage_and_resolves_before_validation()
    {
        var repo=new Repository();var ct=TestContext.Current.CancellationToken;
        var handler=new CreateAthleteHandler(new Resolver(Result<Guid>.Success(Guid.NewGuid())),repo,new CreateAthleteValidator(),new Clock());
        Assert.Equal("validation_error",(await handler.HandleAsync(new("admin","a"),ct)).Error?.Code);Assert.Equal(0,repo.Writes);
        var disabled=new CreateAthleteHandler(new Resolver(Result<Guid>.Failure(new(ErrorKind.Forbidden,"identity_disabled"))),repo,new CreateAthleteValidator(),new Clock());
        Assert.Equal("identity_disabled",(await disabled.HandleAsync(new(null,null),ct)).Error?.Code);
        var result=await handler.HandleAsync(new("RUNNER"," Runner "),ct);Assert.True(result.IsSuccess);
        Assert.Equal("runner",result.Value.Username);Assert.Equal(new Clock().GetUtcNow().UtcDateTime,result.Value.CreatedAtUtc);
        Assert.Equal("Kilometers",result.Value.PreferredDistanceUnit);Assert.Equal(1,repo.Writes);
        repo.Taken=true;Assert.Equal("athlete_already_exists",(await handler.HandleAsync(new("runner","Runner"),ct)).Error?.Code);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>handler.HandleAsync(new("runner","Runner"),new CancellationToken(true)));
    }
}
