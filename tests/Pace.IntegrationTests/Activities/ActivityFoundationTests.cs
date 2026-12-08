using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

public sealed class ActivityFoundationTests
{
    [Theory]
    [InlineData("NotFound","activity_not_found",404)]
    [InlineData("Conflict","active_activity_exists",409)]
    [InlineData("Conflict","activity_identifier_conflict",409)]
    [InlineData("Conflict","invalid_activity_state",409)]
    [InlineData("Conflict","activity_already_finished",409)]
    [InlineData("Conflict","idempotency_conflict",409)]
    [InlineData("Conflict","activity_sequence_gap",409)]
    [InlineData("Conflict","activity_sequence_conflict",409)]
    [InlineData("Conflict","activity_concurrency_conflict",409)]
    public async Task New_results_use_existing_shared_problem_writer(string kind,string code,int status)
    {
        using var factory=new PaceApiFactory();using var client=factory.CreateClient();
        using var response=await client.GetAsync($"/__test/result/{kind}/{code}",TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(response,status,code);
    }
}
