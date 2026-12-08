using Pace.Application.Common;
using Pace.Application.Identity;
using Pace.Application.Identity.GetCurrentIdentity;
namespace Pace.UnitTests.Identity;

public sealed class GetCurrentIdentityHandlerTests
{
    private sealed class Actor : ICurrentActor { public string Issuer => "issuer"; public string Subject => "subject"; }
    private sealed class Store(Result<IdentityDto> result) : IIdentityStore
    {
        public int Reads { get; private set; }
        public Task<Result<IdentityDto>> FindAsync(string issuer, string subject, CancellationToken ct) { Reads++; ct.ThrowIfCancellationRequested(); return Task.FromResult(result); }
        public Task<Result<IdentityDto>> RegisterOrGetAsync(string issuer, string subject, string displayName, CancellationToken ct) => throw new InvalidOperationException("Query attempted a write.");
    }
    [Theory]
    [InlineData("identity_registration_required", ErrorKind.Conflict)]
    [InlineData("identity_disabled", ErrorKind.Forbidden)]
    public async Task Returns_typed_read_outcomes_without_registering(string code, ErrorKind kind)
    {
        var store = new Store(Result<IdentityDto>.Failure(new(kind, code)));
        var result = await new GetCurrentIdentityHandler(new Actor(), store).HandleAsync(new(), TestContext.Current.CancellationToken);
        Assert.Equal(code, result.Error!.Code); Assert.Equal(1, store.Reads);
    }
    [Fact]
    public async Task Returns_identity_projection_and_propagates_cancellation()
    {
        var identity = new IdentityDto(Guid.NewGuid(), "Runner", DateTimeOffset.UtcNow); var store = new Store(Result<IdentityDto>.Success(identity));
        var handler = new GetCurrentIdentityHandler(new Actor(), store);
        Assert.Equal(identity, (await handler.HandleAsync(new(), TestContext.Current.CancellationToken)).Value);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.HandleAsync(new(), new CancellationToken(true)));
    }
}
