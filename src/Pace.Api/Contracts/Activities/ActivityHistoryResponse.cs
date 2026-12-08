using Pace.Application.Activities;
namespace Pace.Api.Contracts.Activities;

public sealed record ActivityHistoryResponse(IReadOnlyList<ActivityResponse> Items,string? NextCursor,bool HasMore)
{
    public static ActivityHistoryResponse From(ActivityHistoryPage page)=>new(page.Items.Select(ActivityResponse.From).ToArray(),page.NextCursor,page.HasMore);
}
