using System.Globalization;
using System.Text.RegularExpressions;
namespace Pace.Api.Contracts.Activities;

public static class ActivityTimestampParser
{
    private static readonly Regex Shape=new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|[+-]\d{2}:\d{2})$",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
    public static DateTimeOffset? Parse(string? value)
    {
        if(value is null||value.Length>40||!Shape.IsMatch(value)||!DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.None,out var instant))return null;
        return instant.ToUniversalTime();
    }
}
