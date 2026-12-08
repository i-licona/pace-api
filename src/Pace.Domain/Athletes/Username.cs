namespace Pace.Domain.Athletes;

public sealed record Username
{
    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
        { "admin", "administrator", "support", "pace", "system", "official", "root" };
    public string Value { get; }
    public Username(string value)
    {
        if (!IsValid(value)) throw new ArgumentException("Invalid athlete username.", nameof(value));
        Value = value.ToLowerInvariant();
    }
    public static bool IsValid(string? value)
    {
        if (value is null || value.Length is < 3 or > 24) return false;
        static bool Letter(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';
        return Letter(value[0]) && value.All(c => Letter(c) || c is >= '0' and <= '9' or '_' or '.')
            && !Reserved.Contains(value.ToLowerInvariant());
    }
}
