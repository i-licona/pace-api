using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class UploadTrackBatchValidationTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("[]", 400, "invalid_request")]
    [InlineData("{\"ownerId\":null}", 400, "invalid_request")]
    [InlineData("{\"batchId\":null,\"batchId\":null}", 400, "invalid_request")]
    [InlineData("{\"batchId\":\"bad\"}", 400, "invalid_request")]
    [InlineData("{\"batchId\":null,\"points\":[]}", 422, "invalid_track_batch")]
    [InlineData("{\"points\":[{\"latitude\":91}]}", 422, "invalid_gps_coordinates")]
    [InlineData("{\"points\":[{\"latitude\":1e400}]}", 422, "invalid_gps_coordinates")]
    [InlineData("{\"points\":[{\"latitude\":NaN}]}", 400, "invalid_request")]
    public async Task Invalid_requests_leave_no_root_points_or_accepted_key(string body, int status, string code)
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        using var response = await client.PostAsync($"/api/v1/activities/{data.Activity.Start.ActivityId}/track-points/batches",
            new StringContent(body, Encoding.UTF8, "application/json"), ct);
        await ProblemContractAssertions.AssertProblem(response, status, code);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.False(await db.TrackUploads.AnyAsync(x => x.ActivityId == data.Activity.Start.ActivityId, ct));
        Assert.False(await db.TrackBatches.AnyAsync(x => x.ActivityId == data.Activity.Start.ActivityId, ct));
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Actual_body_bytes_are_limited_even_without_content_length_and_rejected_key_is_reusable(bool chunked)
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString,
            settings: new Dictionary<string, string?> { ["Tracking:RequestBodyLimitBytes"] = "1024" });
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var url = $"/api/v1/activities/{data.Activity.Start.ActivityId}/track-points/batches";
        var id = Guid.NewGuid();
        var body = System.Text.Json.JsonSerializer.Serialize(new { batchId = id, points = new[] { data.Point(1) } },
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        var bytes = Encoding.UTF8.GetBytes(body + new string(' ', 1025));
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Content = chunked ? new StreamingBody(bytes) : new ByteArrayContent(bytes);
        request.Content.Headers.ContentType = new("application/json");
        if (chunked) request.Headers.TransferEncodingChunked = true;
        using var rejected = await client.SendAsync(request, ct);
        await ProblemContractAssertions.AssertProblem(rejected, 413, "payload_too_large");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.False(await db.TrackUploads.AnyAsync(x => x.ActivityId == data.Activity.Start.ActivityId, ct));
        using var retry = await client.PostAsync(url, new StringContent(body, Encoding.UTF8, "application/json"), ct);
        Assert.Equal(200, (int)retry.StatusCode);
        Assert.Equal("false", Assert.Single(retry.Headers.GetValues("Idempotency-Replayed")));
    }

    [Fact]
    public async Task Authentication_and_current_local_eligibility_precede_tracking_mutation()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        var url = $"/api/v1/activities/{data.Activity.Start.ActivityId}/track-points/batches";
        var body = new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } };
        using var anonymous = factory.CreateClient();
        using var unauthorized = await anonymous.PostAsJsonAsync(url, body, ct);
        await ProblemContractAssertions.AssertProblem(unauthorized, 401, "authentication_required");
        Assert.True(unauthorized.Headers.Contains("WWW-Authenticate"));
        foreach (var active in new[] { false, true })
        {
            var identity = await AthleteTestData.RegisterAsync(factory, active, ct);
            using var client = identity.Client(factory);
            using var denied = await client.PostAsJsonAsync(url, body, ct);
            await ProblemContractAssertions.AssertProblem(denied, active ? 404 : 403, active ? "athlete_not_found" : "identity_disabled");
        }
        using var unregistered = factory.CreateClient();
        unregistered.DefaultRequestHeaders.Authorization = new("Bearer", factory.Oidc.Token(Guid.NewGuid().ToString("N"), scope: ""));
        using var registrationRequired = await unregistered.PostAsJsonAsync(url, body, ct);
        await ProblemContractAssertions.AssertProblem(registrationRequired, 409, "identity_registration_required");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.False(await db.TrackUploads.AnyAsync(x => x.ActivityId == data.Activity.Start.ActivityId, ct));
    }

    [Fact]
    public async Task Ownership_precedes_semantic_validation_and_declared_count_overflow_reserves_no_key()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        var other = await ActivityTestData.RegisterAsync(factory, ct);
        using var outsider = other.Client(factory);
        var bad = new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) with { Latitude = 999 } } };
        foreach (var target in new[] { data.Activity.Start.ActivityId, Guid.NewGuid() })
        {
            using var hidden = await outsider.PostAsJsonAsync($"/api/v1/activities/{target}/track-points/batches", bad, ct);
            await ProblemContractAssertions.AssertProblem(hidden, 404, "activity_not_found");
        }
        using var owner = data.Client(factory);
        var id = Guid.NewGuid();
        var url = $"/api/v1/activities/{data.Activity.Start.ActivityId}/track-points/batches";
        using var tooMany = await owner.PostAsJsonAsync(url,
            new { batchId = id, points = Enumerable.Range(1, 101).Select(n => data.Point(n)) }, ct);
        await ProblemContractAssertions.AssertProblem(tooMany, 413, "track_batch_too_large");
        using var repaired = await owner.PostAsJsonAsync(url, new { batchId = id, points = new[] { data.Point(1) } }, ct);
        Assert.Equal(200, (int)repaired.StatusCode);
        Assert.Equal("false", Assert.Single(repaired.Headers.GetValues("Idempotency-Replayed")));
    }
    private sealed class StreamingBody(byte[] bytes) : HttpContent
    {
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) => stream.WriteAsync(bytes).AsTask();
    }
}
