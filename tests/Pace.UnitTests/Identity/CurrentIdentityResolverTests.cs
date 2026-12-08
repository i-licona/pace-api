using Pace.Application.Common;
using Pace.Application.Identity;
namespace Pace.UnitTests.Identity;

public sealed class CurrentIdentityResolverTests
{
    private sealed class Actor : ICurrentActor { public string Issuer => "trusted-issuer"; public string Subject => "opaque-subject"; }
    private sealed class Store(Result<IdentityDto> result) : IIdentityStore
    {
        public int Reads { get; private set; }
        public Task<Result<IdentityDto>> FindAsync(string issuer, string subject, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested(); Assert.Equal("trusted-issuer", issuer); Assert.Equal("opaque-subject", subject);
            Reads++; return Task.FromResult(result);
        }
        public Task<Result<IdentityDto>> RegisterOrGetAsync(string issuer, string subject, string name, CancellationToken ct) => throw new InvalidOperationException("Resolver must never register.");
    }
    [Theory]
    [InlineData(ErrorKind.Forbidden, "identity_disabled")]
    [InlineData(ErrorKind.Conflict, "identity_registration_required")]
    [InlineData(ErrorKind.Unavailable, "service_unavailable")]
    public async Task Propagates_exact_error_without_writes(ErrorKind kind, string code)
    {
        var error = new ApplicationError(kind, code); var store = new Store(Result<IdentityDto>.Failure(error));
        var result = await new CurrentIdentityResolver(new Actor(), store).ResolveAsync(TestContext.Current.CancellationToken);
        Assert.Same(error, result.Error); Assert.Equal(1, store.Reads);
    }
    [Fact]
    public async Task Returns_only_local_id_and_propagates_cancellation()
    {
        var id = Guid.NewGuid(); var store = new Store(Result<IdentityDto>.Success(new(id, "Local runner", DateTimeOffset.UtcNow)));
        var resolver = new CurrentIdentityResolver(new Actor(), store);
        Assert.Equal(id, (await resolver.ResolveAsync(TestContext.Current.CancellationToken)).Value);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => resolver.ResolveAsync(new CancellationToken(true)));
        Assert.Equal(1, store.Reads);
    }
}
