using NetArchTest.Rules;

namespace Pace.ArchitectureTests;

public sealed class TrackingBoundaryTests
{
    [Fact]
    public void Tracking_inner_layers_are_independent_of_transport_and_spatial_persistence()
    {
        foreach (var assembly in new[] { typeof(Pace.Application.DependencyInjection).Assembly, typeof(Pace.Domain.Events.DomainEvent).Assembly })
        {
            var types = Types.InAssembly(assembly).That().ResideInNamespaceMatching(@"Pace\.(Application|Domain)\.Tracking.*");
            foreach (var forbidden in new[] { "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Npgsql", "NetTopologySuite", "System.Text.Json", "Pace.Infrastructure", "Pace.Api" })
                Assert.True(types.ShouldNot().HaveDependencyOn(forbidden).GetResult().IsSuccessful);
        }
    }

    [Fact]
    public void Tracking_persistence_does_not_depend_on_foreign_domain_aggregates()
    {
        var types = Types.InAssembly(typeof(Pace.Infrastructure.DependencyInjection).Assembly)
            .That().ResideInNamespace("Pace.Infrastructure.Tracking");
        foreach (var forbidden in new[] { "Pace.Domain.Activities", "Pace.Domain.Athletes", "Pace.Domain.Identity" })
            Assert.True(types.ShouldNot().HaveDependencyOn(forbidden).GetResult().IsSuccessful);
    }
}
