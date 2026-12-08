using Pace.Application.Common;
using Pace.Application.Identity;
using Pace.Application.Identity.RegisterIdentity;
using Pace.Application.Identity.GetCurrentIdentity;
namespace Pace.UnitTests.Identity;

public sealed class RegisterIdentityHandlerTests
{
    private sealed class Actor : ICurrentActor { public string Issuer => "https://issuer"; public string Subject => "subject"; }
    private sealed class Store : IIdentityStore
    {
        public int Writes { get; private set; }
        public Task<Result<IdentityDto>> RegisterOrGetAsync(string issuer, string subject, string displayName, CancellationToken ct)
        { Writes++; return Task.FromResult(Result<IdentityDto>.Success(new(Guid.NewGuid(), displayName, DateTimeOffset.UtcNow))); }
        public Task<Result<IdentityDto>> FindAsync(string issuer, string subject, CancellationToken ct) => Task.FromResult(Result<IdentityDto>.Failure(new(ErrorKind.Conflict, "identity_registration_required")));
    }
    [Fact]
    public async Task Validation_prevents_store_writes_and_query_remains_read_only()
    {
        var store = new Store(); var actor = new Actor(); var handler = new RegisterIdentityHandler(actor, store, new RegisterIdentityValidator());
        var invalid = await handler.HandleAsync(new(""), TestContext.Current.CancellationToken); Assert.Equal("validation_failed", invalid.Error!.Code); Assert.Equal(0, store.Writes);
        var missing = await new GetCurrentIdentityHandler(actor, store).HandleAsync(new GetCurrentIdentityQuery(), TestContext.Current.CancellationToken); Assert.Equal("identity_registration_required", missing.Error!.Code); Assert.Equal(0, store.Writes);
        var valid = await handler.HandleAsync(new("Runner"), TestContext.Current.CancellationToken); Assert.True(valid.IsSuccess); Assert.Equal(1, store.Writes);
    }
}
