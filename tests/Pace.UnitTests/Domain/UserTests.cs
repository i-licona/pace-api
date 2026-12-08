using Pace.Domain.Identity;
namespace Pace.UnitTests.Domain;

public sealed class UserTests
{
    [Fact]
    public void New_user_protects_invariants()
    {
        var user = User.Create("  Runner  "); Assert.Equal("Runner", user.DisplayName); Assert.True(user.IsActive);
        Assert.NotEqual(Guid.Empty, user.Id); Assert.Equal(TimeSpan.Zero, user.CreatedAtUtc.Offset);
        Assert.Throws<ArgumentException>(() => User.Create(""));
        var link = ExternalIdentity.Link(user.Id, "https://issuer", "CaseSensitive"); Assert.Equal(user.Id, link.UserId);
        Assert.Equal("CaseSensitive", link.Subject); Assert.Equal(TimeSpan.Zero, link.LinkedAtUtc.Offset);
    }
}
