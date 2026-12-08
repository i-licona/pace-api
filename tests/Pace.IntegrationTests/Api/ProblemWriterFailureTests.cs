using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pace.Api.ErrorHandling;
namespace Pace.IntegrationTests.Api;

public sealed class ProblemWriterFailureTests
{
    private sealed class BrokenService(bool throws) : IProblemDetailsService
    {
        public int Calls { get; private set; }
        public ValueTask WriteAsync(ProblemDetailsContext context) => throw new NotSupportedException();
        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        { Calls++; if (throws) throw new IOException("SECRET-writer"); return ValueTask.FromResult(false); }
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Broken_writer_is_never_retried(bool throws)
    {
        var service = new BrokenService(throws); var responder = new ApiProblemResponder(service, NullLogger<ApiProblemResponder>.Instance);
        var context = new DefaultHttpContext(); context.Response.Body = new MemoryStream();
        await Assert.ThrowsAnyAsync<Exception>(() => responder.WriteAsync(context, ErrorCatalog.Status(500)));
        Assert.False(await responder.WriteAsync(context, ErrorCatalog.Status(500)));
        Assert.Equal(1, service.Calls); Assert.Equal("Failed", context.Items[ApiProblemResponder.StateKey]);
    }
    [Fact]
    public async Task Body_prohibited_or_cancelled_requests_do_not_claim_writer()
    {
        var service = new BrokenService(false); var responder = new ApiProblemResponder(service, NullLogger<ApiProblemResponder>.Instance);
        var context = new DefaultHttpContext();
        Assert.False(await responder.WriteAsync(context, ErrorCatalog.Status(204)));
        context.RequestAborted = new CancellationToken(true);
        Assert.False(await responder.WriteAsync(context, ErrorCatalog.Status(500))); Assert.Equal(0, service.Calls);
    }
}
