using System.Text;
namespace Pace.Domain.Athletes;

public sealed record DisplayName
{
    public string Value { get; }
    public DisplayName(string value)
    {
        if (!IsValid(value)) throw new ArgumentException("Invalid athlete display name.", nameof(value));
        Value = value.Trim();
    }
    public static bool IsValid(string? value) => value is not null && !value.Any(char.IsControl)
        && value.Trim().EnumerateRunes().Count() is >= 2 and <= 60;
}
