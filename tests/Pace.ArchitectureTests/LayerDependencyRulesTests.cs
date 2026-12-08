using NetArchTest.Rules;
using Pace.Domain.Events;
using Xunit;

namespace Pace.ArchitectureTests;

public sealed class LayerDependencyRulesTests
{
    [Fact]
    public void Domain_does_not_depend_on_framework_or_persistence_assemblies()
    {
        var domainTypes = Types.InAssembly(typeof(DomainEvent).Assembly)
            .That()
            .ResideInNamespace("Pace.Domain");

        Assert.True(domainTypes.ShouldNot().HaveDependencyOn("Microsoft.EntityFrameworkCore").GetResult().IsSuccessful);
        Assert.True(domainTypes.ShouldNot().HaveDependencyOn("Microsoft.AspNetCore").GetResult().IsSuccessful);
        foreach (var forbidden in new[] { "Npgsql", "FluentValidation", "Microsoft.IdentityModel", "System.Net.Http" })
            Assert.True(domainTypes.ShouldNot().HaveDependencyOn(forbidden).GetResult().IsSuccessful);
    }

    [Fact]
    public void Application_does_not_depend_on_outer_projects()
    {
        var applicationTypes = Types.InAssembly(typeof(Pace.Application.DependencyInjection).Assembly)
            .That()
            .ResideInNamespace("Pace.Application");

        Assert.True(applicationTypes.ShouldNot().HaveDependencyOn("Pace.Infrastructure").GetResult().IsSuccessful);
        Assert.True(applicationTypes.ShouldNot().HaveDependencyOn("Pace.Api").GetResult().IsSuccessful);
        foreach (var forbidden in new[] { "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.IdentityModel", "System.Text.Json", "System.Net.Http" })
            Assert.True(applicationTypes.ShouldNot().HaveDependencyOn(forbidden).GetResult().IsSuccessful);
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_presentation()
    {
        var infrastructureTypes = Types.InAssembly(typeof(Pace.Infrastructure.DependencyInjection).Assembly)
            .That()
            .ResideInNamespace("Pace.Infrastructure");

        Assert.True(infrastructureTypes.ShouldNot().HaveDependencyOn("Pace.Api").GetResult().IsSuccessful);
    }

    [Fact]
    public void Api_endpoints_do_not_depend_on_the_database_context()
    {
        var endpointTypes = Types.InAssembly(typeof(global::Program).Assembly)
            .That()
            .ResideInNamespace("Pace.Api.Endpoints");

        Assert.True(endpointTypes.ShouldNot()
            .HaveDependencyOn("Pace.Infrastructure.Persistence.PaceDbContext")
            .GetResult()
            .IsSuccessful);
    }
    [Fact]
    public void Athlete_use_cases_access_identity_only_through_resolver_contract()
    {
        var types=Types.InAssembly(typeof(Pace.Application.DependencyInjection).Assembly).That().ResideInNamespace("Pace.Application.Athletes");
        foreach(var forbidden in new[]{"Pace.Application.Identity.IIdentityStore","Pace.Application.Identity.ICurrentActor","Pace.Domain.Identity","System.Security.Claims"})
            Assert.True(types.ShouldNot().HaveDependencyOn(forbidden).GetResult().IsSuccessful);
        var repository=Types.InAssembly(typeof(Pace.Infrastructure.DependencyInjection).Assembly).That().ResideInNamespace("Pace.Infrastructure.Athletes");
        Assert.True(repository.ShouldNot().HaveDependencyOn("Pace.Domain.Identity").GetResult().IsSuccessful);
    }

    [Fact]
    public void Activities_only_resolve_current_owner_through_public_athlete_contract()
    {
        var types=Types.InAssembly(typeof(Pace.Application.DependencyInjection).Assembly).That().ResideInNamespace("Pace.Application.Activities");
        foreach(var forbidden in new[]{"Pace.Application.Identity","Pace.Application.Athletes.IAthleteRepository","Pace.Domain.Athletes","Pace.Domain.Identity","System.Security.Claims"})
            Assert.True(types.ShouldNot().HaveDependencyOn(forbidden).GetResult().IsSuccessful);
        var repository=Types.InAssembly(typeof(Pace.Infrastructure.DependencyInjection).Assembly).That().ResideInNamespace("Pace.Infrastructure.Activities");
        foreach(var forbidden in new[]{"Pace.Domain.Athletes","Pace.Domain.Identity"})Assert.True(repository.ShouldNot().HaveDependencyOn(forbidden).GetResult().IsSuccessful);
    }

}
