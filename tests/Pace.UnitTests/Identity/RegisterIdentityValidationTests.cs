using Pace.Application.Identity.RegisterIdentity;
namespace Pace.UnitTests.Identity;

public sealed class RegisterIdentityValidationTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a\nb")]
    public async Task Rejects_invalid_display_names(string name) => Assert.False((await new RegisterIdentityValidator().ValidateAsync(new RegisterIdentityCommand(name), TestContext.Current.CancellationToken)).IsValid);
    [Fact]
    public async Task Counts_unicode_scalars_not_utf16_characters()
    {
        var validator = new RegisterIdentityValidator();
        Assert.True((await validator.ValidateAsync(new RegisterIdentityCommand(string.Concat(Enumerable.Repeat("🏃", 100))), TestContext.Current.CancellationToken)).IsValid);
        Assert.False((await validator.ValidateAsync(new RegisterIdentityCommand(new string('x', 101)), TestContext.Current.CancellationToken)).IsValid);
    }
}
