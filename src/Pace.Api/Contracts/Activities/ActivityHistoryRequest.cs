using System.Globalization;
using System.Text;
using Pace.Application.Activities.GetActivityHistory;
namespace Pace.Api.Contracts.Activities;

public sealed record ActivityHistoryRequest(GetActivityHistoryQuery Query)
{
    public static ValueTask<ActivityHistoryRequest> BindAsync(HttpContext context)
    {
        foreach(var item in context.Request.Query)
            if(item.Key is not ("limit" or "cursor" or "status" or "startedFrom" or "startedTo")||item.Value.Count!=1)throw new BadHttpRequestException("Unknown or duplicate history query value.",400);
        string? Value(string key)=>context.Request.Query.TryGetValue(key,out var value)?value.ToString():null;
        var cursor=Value("cursor");if(cursor is not null&&Encoding.UTF8.GetByteCount(cursor)>4096)throw new BadHttpRequestException("Cursor exceeds permitted size.",400);
        List<string> invalid=[];int? limit=null;
        if(Value("limit") is {} raw){if(int.TryParse(raw,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var parsed))limit=parsed;else invalid.Add("limit");}
        DateTimeOffset? Time(string field)
        {
            var raw=Value(field);if(raw is null)return null;
            var parsed=ActivityTimestampParser.Parse(raw);if(parsed is null)invalid.Add(field);return parsed;
        }
        return ValueTask.FromResult(new ActivityHistoryRequest(new GetActivityHistoryQuery(limit,Value("status"),Time("startedFrom"),Time("startedTo"),cursor,invalid)));
    }
}
