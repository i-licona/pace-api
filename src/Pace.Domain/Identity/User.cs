using System.Text;
namespace Pace.Domain.Identity;

public sealed class User
{
    public Guid Id { get; private set; }
    public string DisplayName { get; private set; } = "";
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    private User() { }
    public static bool ValidDisplayName(string? value) => value is not null &&
        value.Trim().EnumerateRunes().Count() is >= 1 and <= 100 && !value.Any(char.IsControl);
    public static User Create(string displayName)
    {
        if (!ValidDisplayName(displayName)) throw new ArgumentException("Invalid display name.", nameof(displayName));
        return new() { Id = Guid.NewGuid(), DisplayName = displayName.Trim(), IsActive = true, CreatedAtUtc = DateTimeOffset.UtcNow };
    }
}
