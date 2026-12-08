using Microsoft.Net.Http.Headers;
using Pace.Application.Athletes;
namespace Pace.Api.Athletes;

public static class AthleteRevisionCodec
{
    public static string Encode(Guid version) => $"\"athlete-{version:N}\"";
    public static RevisionCondition Decode(IHeaderDictionary headers)
    {
        if (!headers.TryGetValue("If-Match", out var values)) return new(RevisionState.Missing);
        if (values.Count != 1 || string.IsNullOrWhiteSpace(values[0]) || !EntityTagHeaderValue.TryParse(values[0], out var tag) || tag.Tag.Value == "*") return new(RevisionState.Invalid);
        var text = tag.Tag.Value!;
        if (!tag.IsWeak && text.Length == 42 && text.StartsWith("\"athlete-", StringComparison.Ordinal)
            && Guid.TryParseExact(text.AsSpan(9,32), "N", out var revision) && text == Encode(revision))
            return new(RevisionState.Exact, revision);
        return new(RevisionState.NonMatching);
    }
}
