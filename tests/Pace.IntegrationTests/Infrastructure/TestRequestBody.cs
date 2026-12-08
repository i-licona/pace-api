using System.IO.Pipelines;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
namespace Pace.IntegrationTests.Infrastructure;

// TestServer's pre-created pipe must agree with bodies assigned in SendAsync callbacks.
internal sealed class TestRequestBody(Stream body) : IRequestBodyPipeFeature, IHttpRequestBodyDetectionFeature
{
    public PipeReader Reader { get; } = PipeReader.Create(body);
    public bool CanHaveBody => true;
    public static void Set(HttpContext context, Stream stream, long length)
    {
        context.Request.Body=stream;context.Request.ContentLength=length;
        var feature=new TestRequestBody(stream);
        context.Features.Set<IRequestBodyPipeFeature>(feature);
        context.Features.Set<IHttpRequestBodyDetectionFeature>(feature);
    }
}
