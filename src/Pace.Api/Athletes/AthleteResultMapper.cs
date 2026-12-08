using Pace.Api.Contracts.Athletes;
using Pace.Api.ErrorHandling;
using Pace.Application.Athletes;
using Pace.Application.Common;
namespace Pace.Api.Athletes;

public static class AthleteResultMapper
{
    public static IResult ToAthleteHttp(this Result<AthleteDto> result, bool created = false) => result.IsSuccess
        ? new SuccessResult(result.Value, created) : result.ToHttp(AthleteResponse.From);
    private sealed class SuccessResult(AthleteDto profile, bool created) : IResult
    {
        public async Task ExecuteAsync(HttpContext context)
        {
            context.Response.Headers.ETag = AthleteRevisionCodec.Encode(profile.Version);
            context.Response.Headers.CacheControl = "no-store";
            if (created) context.Response.Headers.Location = "/api/v1/athletes/me";
            await Results.Json(AthleteResponse.From(profile), statusCode: created ? 201 : 200).ExecuteAsync(context);
        }
    }
}
