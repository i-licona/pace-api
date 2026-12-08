using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

public sealed class AthleteProblemDetailsTests
{
    [Theory]
    [InlineData("NotFound", "athlete_not_found", 404)]
    [InlineData("Conflict", "athlete_already_exists", 409)]
    [InlineData("Conflict", "username_already_taken", 409)]
    [InlineData("Validation", "validation_error", 422)]
    [InlineData("Validation", "validation_failed", 400)]
    [InlineData("Validation", "invalid_request", 400)]
    [InlineData("PreconditionRequired", "precondition_required", 428)]
    [InlineData("PreconditionFailed", "athlete_concurrency_conflict", 412)]
    [InlineData("Conflict", "ATHLETE_ALREADY_EXISTS", 500)]
    public async Task Maps_allowlisted_errors_through_existing_writer(string kind, string code, int status)
    {
        using var factory = new PaceApiFactory(); using var client = factory.CreateClient();
        using var response = await client.GetAsync($"/__test/result/{kind}/{code}?private=secret", TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(response, status, status == 500 ? "internal_error" : code);
    }
}
