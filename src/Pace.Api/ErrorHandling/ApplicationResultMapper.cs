using Microsoft.AspNetCore.Authentication;
using Pace.Application.Common;
namespace Pace.Api.ErrorHandling;

public static class ApplicationResultMapper
{
    public static IResult ToHttp<T>(this Result<T> result) => result.IsSuccess ? Results.Ok(result.Value) : new ErrorResult(result.Error!);
    public static IResult ToHttp<T, TResponse>(this Result<T> result, Func<T, TResponse> map) => result.IsSuccess ? Results.Ok(map(result.Value)) : new ErrorResult(result.Error!);
    private sealed class ErrorResult(ApplicationError error) : IResult
    {
        public async Task ExecuteAsync(HttpContext context)
        {
            var descriptor = ProblemExtensionMapper.Map(ErrorCatalog.Application(error), error.Details).Descriptor;
            if (descriptor.Status == 403) await context.ForbidAsync();
            await context.RequestServices.GetRequiredService<ApiProblemResponder>().WriteAsync(context, descriptor, descriptor.Code == "internal_error" ? null : error.Failures, error.Details);
        }
    }
}
