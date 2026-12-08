namespace Pace.Application.Athletes;

public readonly record struct FieldChange<T>(bool IsSpecified, T? Value)
{
    public static FieldChange<T> Specified(T? value) => new(true, value);
}
