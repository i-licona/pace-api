using FluentValidation;
using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Application.Activities.GetActivityHistory;

public sealed record GetActivityHistoryQuery(int? Limit=null,string? Status=null,DateTimeOffset? StartedFrom=null,DateTimeOffset? StartedTo=null,string? Cursor=null,IReadOnlyList<string>? InvalidFields=null);
public sealed class GetActivityHistoryValidator:AbstractValidator<GetActivityHistoryQuery>
{
    public GetActivityHistoryValidator()
    {
        RuleFor(x=>x).Custom((q,context)=>
        {
            foreach(var field in q.InvalidFields??[])context.AddFailure(new FluentValidation.Results.ValidationFailure(field,"Provide a valid query value."){ErrorCode="invalid_filter"});
        });
        RuleFor(x=>x.Limit).Must(x=>x is null or >=1 and <=100).WithMessage("Use a limit between one and one hundred.").WithErrorCode("invalid_limit").OverridePropertyName("limit");
        RuleFor(x=>x.Status).Must(x=>x is null||Enum.TryParse<ActivityStatus>(x,false,out var status)&&Enum.IsDefined(status)&&status.ToString()==x)
            .WithMessage("Choose a supported activity state.").WithErrorCode("invalid_status").OverridePropertyName("status");
        RuleFor(x=>x.StartedFrom).Must(x=>x is null||x.Value.Offset==TimeSpan.Zero&&ActivityTimeRules.IsRepresentable(x.Value)).WithMessage("Use a UTC microsecond timestamp.").WithErrorCode("invalid_date").OverridePropertyName("startedFrom");
        RuleFor(x=>x.StartedTo).Must(x=>x is null||x.Value.Offset==TimeSpan.Zero&&ActivityTimeRules.IsRepresentable(x.Value)).WithMessage("Use a UTC microsecond timestamp.").WithErrorCode("invalid_date").OverridePropertyName("startedTo");
        RuleFor(x=>x).Must(x=>!x.StartedFrom.HasValue||!x.StartedTo.HasValue||x.StartedFrom<x.StartedTo).WithMessage("Start range must be nonempty and ordered.").WithErrorCode("invalid_range").OverridePropertyName("startedTo");
    }
}
public sealed class GetActivityHistoryHandler(ICurrentAthleteResolver resolver,IActivityHistoryReader reader,IActivityHistoryCursorCodec codec,IValidator<GetActivityHistoryQuery> validator,TimeProvider clock)
{
    public async Task<Result<ActivityHistoryPage>> HandleAsync(GetActivityHistoryQuery query,CancellationToken ct)
    {
        var owner=await resolver.ResolveAsync(ct);if(!owner.IsSuccess)return Result<ActivityHistoryPage>.Failure(owner.Error!);
        var validation=await validator.ValidateAsync(query,ct);
        if(!validation.IsValid)return Result<ActivityHistoryPage>.Failure(new(ErrorKind.Validation,"validation_error",validation.Errors.Select(e=>new ValidationFailure(e.PropertyName,e.ErrorCode,e.ErrorMessage)).ToArray()));
        var filter=new ActivityHistoryFilter(query.Status,query.StartedFrom,query.StartedTo);ActivityHistoryPosition? position=null;
        if(query.Cursor is not null)
        {
            var decoded=codec.Decode(query.Cursor,owner.Value,filter);if(!decoded.IsSuccess)return Result<ActivityHistoryPage>.Failure(decoded.Error!);position=decoded.Value;
        }
        var limit=query.Limit??20;var read=await reader.ReadAsync(owner.Value.AthleteId,filter,position,limit,ct);
        if(!read.IsSuccess)return Result<ActivityHistoryPage>.Failure(read.Error!);
        var more=read.Value.Count>limit;var rows=read.Value.Take(limit).ToArray();var observation=ActivityTimeRules.NormalizeServer(clock.GetUtcNow());
        return Result<ActivityHistoryPage>.Success(new(rows.Select(a=>ActivitySnapshot.From(a,observation)).ToArray(),more?codec.Encode(owner.Value,filter,new(rows[^1].StartedAtUtc,rows[^1].Id)):null,more));
    }
}
