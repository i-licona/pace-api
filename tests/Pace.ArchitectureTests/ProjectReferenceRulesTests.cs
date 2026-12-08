using System.Xml.Linq;
using Xunit;

namespace Pace.ArchitectureTests;

public sealed class ProjectReferenceRulesTests
{
    private static readonly IReadOnlyDictionary<string, string[]> ApprovedReferences =
        new Dictionary<string, string[]>
        {
            ["Pace.Domain"] = [],
            ["Pace.Application"] = ["Pace.Domain"],
            ["Pace.Infrastructure"] = ["Pace.Application", "Pace.Domain"],
            ["Pace.Api"] = ["Pace.Application", "Pace.Infrastructure"],
            ["Pace.UnitTests"] = ["Pace.Application", "Pace.Domain"],
            ["Pace.IntegrationTests"] = ["Pace.Api"],
            ["Pace.ArchitectureTests"] =
            [
                "Pace.Domain",
                "Pace.Application",
                "Pace.Infrastructure",
                "Pace.Api",
            ],
        };

    [Fact]
    public void Project_references_match_the_approved_graph()
    {
        var root = FindRepositoryRoot();

        foreach (var (project, approvedReferences) in ApprovedReferences)
        {
            var projectFile = FindProjectFile(root, project);
            var actualReferences = XDocument.Load(projectFile)
                .Descendants("ProjectReference")
                .Select(reference => Path.GetFileNameWithoutExtension(
                    (string?)reference.Attribute("Include")))
                .Where(name => name is not null)
                .ToHashSet(StringComparer.Ordinal);

            Assert.True(
                actualReferences.SetEquals(approvedReferences),
                $"{project} references [{string.Join(", ", actualReferences)}], expected [{string.Join(", ", approvedReferences)}].");
        }
    }

    [Fact]
    public void Production_project_graph_has_no_cycles()
    {
        var root = FindRepositoryRoot();
        var productionProjects = new[]
        {
            "Pace.Domain",
            "Pace.Application",
            "Pace.Infrastructure",
            "Pace.Api",
        };
        var references = productionProjects.ToDictionary(
            project => project,
            project => XDocument.Load(FindProjectFile(root, project))
                .Descendants("ProjectReference")
                .Select(reference => Path.GetFileNameWithoutExtension(
                    (string?)reference.Attribute("Include")))
                .OfType<string>()
                .Where(name => productionProjects.Contains(name, StringComparer.Ordinal))
                .ToArray(),
            StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var active = new HashSet<string>(StringComparer.Ordinal);

        bool Visit(string project)
        {
            if (active.Contains(project))
            {
                return false;
            }

            if (!visited.Add(project))
            {
                return true;
            }

            active.Add(project);
            foreach (var reference in references[project])
            {
                if (!Visit(reference))
                {
                    return false;
                }
            }

            active.Remove(project);
            return true;
        }

        Assert.All(productionProjects, project => Assert.True(Visit(project), $"Cycle detected at {project}."));
    }

    [Fact]
    public void Athlete_repository_does_not_query_identity_sets_or_introduce_packages()
    {
        var root=FindRepositoryRoot();var source=File.ReadAllText(Path.Combine(root,"src/Pace.Infrastructure/Athletes/EfAthleteRepository.cs"));
        foreach(var forbidden in new[]{".Users", ".ExternalIdentities", "Set<User>", "identity.users", "identity.external_identities"}) Assert.DoesNotContain(forbidden,source);
        var production=Directory.GetFiles(Path.Combine(root,"src"),"*.csproj",SearchOption.AllDirectories);
        Assert.Equal(4,production.Length);
        var domain=XDocument.Load(FindProjectFile(root,"Pace.Domain"));Assert.Empty(domain.Descendants("PackageReference"));
    }


    [Fact]
    public void Activity_persistence_does_not_query_foreign_sets()
    {
        var root=FindRepositoryRoot();
        foreach(var file in new[]{"EfActivityRepository.cs","EfActivityHistoryReader.cs"})
        {
            var source=File.ReadAllText(Path.Combine(root,"src/Pace.Infrastructure/Activities",file));
            foreach(var forbidden in new[]{".Athletes",".Users",".ExternalIdentities","identity.users","athletes.athletes"})Assert.DoesNotContain(forbidden,source);
        }
    }

    private static string FindProjectFile(string root, string project)
    {
        var projectDirectory = project switch
        {
            "Pace.Domain" or "Pace.Application" or "Pace.Infrastructure" or "Pace.Api" => "src",
            _ => "tests",
        };

        return Path.Combine(root, projectDirectory, project, $"{project}.csproj");
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Pace.sln")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not locate Pace.sln from the test output directory.");
    }
}
