using Pace.Api.ErrorHandling;
using Pace.Application.Common;
using Pace.Application.Tracking;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Pace.IntegrationTests.Infrastructure;
using System.Text.Json;

namespace Pace.IntegrationTests.Tracking;

public sealed class TrackingProblemDetailsTests
{
    [Theory]
    [InlineData("invalid_gps_coordinates", ErrorKind.Validation, 422)]
    [InlineData("invalid_gps_timestamp", ErrorKind.Validation, 422)]
    [InlineData("invalid_track_batch", ErrorKind.Validation, 422)]
    [InlineData("track_batch_too_large", ErrorKind.Validation, 413)]
    [InlineData("track_batch_conflict", ErrorKind.Conflict, 409)]
    [InlineData("track_point_conflict", ErrorKind.Conflict, 409)]
    [InlineData("track_upload_already_completed", ErrorKind.Conflict, 409)]
    [InlineData("track_incomplete", ErrorKind.Conflict, 409)]
    [InlineData("track_concurrency_conflict", ErrorKind.Conflict, 409)]
    public void Tracking_errors_use_stable_code_and_status(string code, ErrorKind kind, int status)
    {
        var descriptor = ErrorCatalog.Application(new(kind, code));
        Assert.Equal(status, descriptor.Status);
        Assert.Equal(code, descriptor.Code);
    }

    [Fact]
    public async Task Incomplete_details_are_written_once_by_the_existing_problem_service()
    {
        using var factory = new PaceApiFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Response.Body = new MemoryStream();
        var details = new TrackIncompleteDetails([new(2, 3)], false, 2, 4, 4, 4);
        var result = Result<int>.Failure(TrackingErrors.Incomplete(details)).ToHttp();
        await result.ExecuteAsync(context);
        var length = context.Response.Body.Length;
        await result.ExecuteAsync(context);
        Assert.Equal(length, context.Response.Body.Length);
        Assert.Equal(409, context.Response.StatusCode);
        Assert.Equal("no-store", context.Response.Headers.CacheControl);
        context.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(context.Response.Body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("track_incomplete", json.RootElement.GetProperty("errorCode").GetString());
        Assert.Equal(2, json.RootElement.GetProperty("missingSequenceRanges")[0].GetProperty("from").GetInt64());
        Assert.False(json.RootElement.TryGetProperty("details", out _));
    }

    [Fact]
    public async Task Unsupported_details_normalize_before_forbid_without_disclosing_validation_data()
    {
        using var factory = new PaceApiFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Response.Body = new MemoryStream();
        var details = new TrackIncompleteDetails([new(1, 1)], false, 0, 0, 1, 1);
        var error = new ApplicationError(ErrorKind.Forbidden, "access_denied", [new("PRIVATE", "PRIVATE", "PRIVATE-coordinate")], details);
        await Result<int>.Failure(error).ToHttp().ExecuteAsync(context);
        Assert.Equal(500, context.Response.StatusCode);
        Assert.False(context.Response.Headers.ContainsKey("WWW-Authenticate"));
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync(TestContext.Current.CancellationToken);
        Assert.Contains("internal_error", body);
        Assert.DoesNotContain("PRIVATE", body);
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(3, 2)]
    [InlineData(1, 5)]
    public void Invalid_integer_ranges_fail_closed(long from, long to)
    {
        var details = new TrackIncompleteDetails([new(from, to)], false, 1, 1, 4, 4);
        Assert.Equal(500, ProblemExtensionMapper.Map(ErrorCatalog.Application(TrackingErrors.Incomplete(details)), details).Descriptor.Status);
    }
}
