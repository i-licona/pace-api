using System.Text;
using Microsoft.AspNetCore.Http;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class AthleteTransportTests(PostgresFixture postgres)
{
    [Theory][InlineData("text/plain")][InlineData("application/problem+json")][InlineData("application/merge-patch+json")]
    public async Task Write_routes_accept_only_application_json(string mediaType)
    {
        var setup=await UpdateAthleteEndpointTests.Setup(postgres);using var factory=setup.Factory;using var client=setup.Client;
        foreach(var method in new[]{HttpMethod.Post,HttpMethod.Patch})
        foreach(var body in new[]{"{\"displayName\":\"Other\"}","{"})
        {
            using var request=new HttpRequestMessage(method,method==HttpMethod.Post?"/api/v1/athletes":"/api/v1/athletes/me")
            {Content=new StringContent(body,Encoding.UTF8,mediaType)};
            request.Headers.TryAddWithoutValidation("If-Match",setup.Tag);
            using var response=await client.SendAsync(request,TestContext.Current.CancellationToken);await ProblemContractAssertions.AssertProblem(response,415,"unsupported_media_type");
        }
    }
    private sealed class LimitedBody:Stream
    {
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override void Flush()=>throw new NotSupportedException();public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
        public override void SetLength(long value)=>throw new NotSupportedException();public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
        public override int Read(byte[] buffer,int offset,int count)=>throw new BadHttpRequestException("PRIVATE-size-limit",413);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken ct=default)=>throw new BadHttpRequestException("PRIVATE-size-limit",413);
        public override Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken ct)=>throw new BadHttpRequestException("PRIVATE-size-limit",413);
    }
    [Fact]
    public async Task Managed_body_limit_on_actual_route_uses_shared_413_writer()
    {
        var setup=await UpdateAthleteEndpointTests.Setup(postgres);using var factory=setup.Factory;using var client=setup.Client;
        var context=await factory.Server.SendAsync(c=>
        {
            c.Request.Method="PATCH";c.Request.Path="/api/v1/athletes/me";c.Request.ContentType="application/json";
            c.Request.Headers.Authorization=client.DefaultRequestHeaders.Authorization!.ToString();c.Request.Headers["If-Match"]=setup.Tag;
            TestRequestBody.Set(c,new LimitedBody(),100);
        },TestContext.Current.CancellationToken);
        Assert.Equal(413,context.Response.StatusCode);Assert.Equal("application/problem+json",context.Response.ContentType);
        using var json=await System.Text.Json.JsonDocument.ParseAsync(context.Response.Body,cancellationToken:TestContext.Current.CancellationToken);
        Assert.Equal("payload_too_large",json.RootElement.GetProperty("errorCode").GetString());Assert.DoesNotContain("PRIVATE",json.RootElement.GetRawText());
    }
    [Fact]
    public async Task Foreign_revision_never_selects_or_changes_another_owners_profile()
    {
        var first=await UpdateAthleteEndpointTests.Setup(postgres);var second=await UpdateAthleteEndpointTests.Setup(postgres);
        using var f1=first.Factory;using var f2=second.Factory;using var c1=first.Client;using var c2=second.Client;
        using var response=await UpdateAthleteEndpointTests.Patch(c1,"{\"displayName\":\"Foreign edit\"}",second.Tag);
        await ProblemContractAssertions.AssertProblem(response,412,"athlete_concurrency_conflict");
        using var read=await c2.GetAsync("/api/v1/athletes/me",TestContext.Current.CancellationToken);Assert.Equal(second.Tag,read.Headers.ETag!.ToString());
    }
    [Fact]
    public async Task Missing_body_on_write_routes_is_invalid_request()
    {
        var setup=await UpdateAthleteEndpointTests.Setup(postgres);using var factory=setup.Factory;using var client=setup.Client;
        foreach(var method in new[]{HttpMethod.Post,HttpMethod.Patch})
        {
            using var request=new HttpRequestMessage(method,method==HttpMethod.Post?"/api/v1/athletes":"/api/v1/athletes/me");
            using var response=await client.SendAsync(request,TestContext.Current.CancellationToken);
            await ProblemContractAssertions.AssertProblem(response,400,"invalid_request");
        }
    }

}
