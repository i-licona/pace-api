using System.Text;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityBindingTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("null",400)][InlineData("[]",400)][InlineData("{",400)][InlineData("{\"owner\":\"forged\"}",400)]
    [InlineData("{\"sequenceNumber\":\"1\"}",400)][InlineData("{\"operationId\":7}",400)][InlineData("{\"operationId\":\"bad\"}",400)]
    [InlineData("{\"sequenceNumber\":1,\"sequenceNumber\":2}",400)][InlineData("{}",422)]
    [InlineData("{\"sequenceNumber\":null}",422)]
    public async Task Malformed_or_missing_semantic_values_are_distinct_and_do_not_persist(string body,int status)
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);
        using var response=await client.PostAsync("/api/v1/activities",new StringContent(body,Encoding.UTF8,"application/json"),ct);
        await ProblemContractAssertions.AssertProblem(response,status,status==400?"invalid_request":"validation_error");
        using var history=await client.GetAsync("/api/v1/activities",ct);var page=await history.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);Assert.Empty(page.GetProperty("items").EnumerateArray());
    }
    [Theory][InlineData("text/plain")][InlineData("application/problem+json")][InlineData("application/merge-patch+json")]
    public async Task Unsupported_media_is_rejected_before_deserializing_even_malformed_body(string media)
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);
        foreach(var body in new[]{"{}","{"})
        {
            using var response=await client.PostAsync("/api/v1/activities",new StringContent(body,Encoding.UTF8,media),ct);await ProblemContractAssertions.AssertProblem(response,415,"unsupported_media_type");
        }
        using var missing=await client.PostAsync("/api/v1/activities",null,ct);await ProblemContractAssertions.AssertProblem(missing,400,"invalid_request");
    }
    [Theory]
    [InlineData("2020-01-01T12:00:00",422)][InlineData("2020-01-01T12:00:00.1234561Z",422)][InlineData("not-time",422)]
    [InlineData("2020-01-01T12:00:00.123456Z",201)][InlineData("2020-01-01T12:00:00.1234560Z",201)]
    public async Task Timestamp_precision_and_explicit_offset_are_enforced_without_rounding(string time,int status)
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);
        var id=Guid.NewGuid();var operation=Guid.NewGuid();
        using var response=await client.PostAsJsonAsync("/api/v1/activities",new{activityId=id,operationId=operation,sequenceNumber=1,startedAtUtc=time},ct);
        if(status==422)
        {
            var problem=await ProblemContractAssertions.AssertProblem(response,status,"validation_error");Assert.True(problem.GetProperty("errors").TryGetProperty("startedAtUtc",out _));
        }
        else
        {
            Assert.Equal(status,(int)response.StatusCode);
            using var retry=await client.PostAsJsonAsync("/api/v1/activities",new{activityId=id.ToString().ToUpperInvariant(),operationId=operation.ToString().ToUpperInvariant(),sequenceNumber=1,startedAtUtc="2020-01-01T07:00:00.123456-05:00"},ct);
            Assert.Equal(200,(int)retry.StatusCode);Assert.Equal("true",Assert.Single(retry.Headers.GetValues("Idempotency-Replayed")));
        }
    }
    private sealed class LimitedBody:Stream
    {
        public override bool CanRead=>true;public override bool CanWrite=>false;public override bool CanSeek=>false;
        public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override void Flush()=>throw new NotSupportedException();public override long Seek(long o,SeekOrigin s)=>throw new NotSupportedException();public override void SetLength(long l)=>throw new NotSupportedException();
        public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();public override int Read(byte[] b,int o,int c)=>throw new BadHttpRequestException("PRIVATE-size",413);
        public override ValueTask<int> ReadAsync(Memory<byte> b,CancellationToken ct=default)=>throw new BadHttpRequestException("PRIVATE-size",413);
    }
    [Fact]
    public async Task Managed_size_exception_on_actual_route_has_one_safe_413_body()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);
        var context=await factory.Server.SendAsync(c=>{c.Request.Method="POST";c.Request.Path="/api/v1/activities";c.Request.ContentType="application/json";c.Request.Headers.Authorization=client.DefaultRequestHeaders.Authorization!.ToString();TestRequestBody.Set(c,new LimitedBody(),100);},ct);
        Assert.Equal(413,context.Response.StatusCode);Assert.Equal("application/problem+json",context.Response.ContentType);
        using var document=await System.Text.Json.JsonDocument.ParseAsync(context.Response.Body,cancellationToken:ct);Assert.Equal("payload_too_large",document.RootElement.GetProperty("errorCode").GetString());
    }
}
