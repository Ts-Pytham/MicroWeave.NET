using System.Reflection;
using System.Xml.Linq;
using FluentAssertions;
using MicroWeave.Core.Application;

namespace MicroWeave.Core.ArchitectureTests;

public sealed class DependencyTests
{
    [Fact]
    public void Core_ReferencesOnlyTheBaseClassLibrary()
    {
        var references = typeof(IUseCase<,>).Assembly.GetReferencedAssemblies();

        references.Should().NotContain(reference =>
            reference.Name == null || !reference.Name.StartsWith("System.", StringComparison.Ordinal));
    }

    [Fact]
    public void Projects_ReferenceOnlyAllowedRepositoryAreas()
    {
        var root = typeof(DependencyTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "RepositoryRoot").Value!;
        string[] areas = ["src", "templates", "samples", "tests"];
        var projects = areas.Select(area => Path.Combine(root, area))
            .Where(Directory.Exists)
            .SelectMany(area => Directory.EnumerateFiles(area, "*.csproj", SearchOption.AllDirectories))
            .Where(project => !RelativePath(root, project).Split('/').Any(part => part is "bin" or "obj"))
            .ToArray();

        projects.Should().Contain(project => RelativePath(root, project) == "src/MicroWeave.Core/MicroWeave.Core.csproj");

        var violations = new List<string>();
        foreach (var project in projects)
        {
            var source = RelativePath(root, project);
            var references = XDocument.Load(project).Descendants()
                .Where(element => element.Name.LocalName == "ProjectReference")
                .SelectMany(element => ((string?)element.Attribute("Include") ?? "")
                    .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

            foreach (var reference in references)
            {
                var destination = Path.GetFullPath(reference.Replace('\\', '/'), Path.GetDirectoryName(project)!);
                var target = RelativePath(root, destination);
                if (!AllowsReference(source, target))
                {
                    violations.Add($"{source} -> {target}");
                }
            }
        }

        violations.Should().BeEmpty();
    }

    private static string RelativePath(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

    private static bool AllowsReference(string source, string target)
    {
        var targetArea = target.Split('/')[0];
        if (source.StartsWith("tests/Core/", StringComparison.Ordinal))
        {
            return targetArea == "src" || target.StartsWith("tests/Core/", StringComparison.Ordinal);
        }

        return source.Split('/')[0] switch
        {
            "src" => targetArea == "src",
            "templates" => targetArea == "templates",
            "samples" => AllowsSampleReference(source, target, targetArea),
            "tests" => targetArea is "src" or "samples" or "templates" or "tests",
            _ => false
        };
    }

    private static bool AllowsSampleReference(string source, string target, string targetArea)
    {
        const string servicesDirectory = "samples/Services/";
        if (!source.StartsWith(servicesDirectory, StringComparison.Ordinal))
        {
            return targetArea is "src" or "samples";
        }

        if (source.EndsWith(".Domain.csproj", StringComparison.Ordinal))
        {
            return false;
        }

        var sameService = target.StartsWith(servicesDirectory, StringComparison.Ordinal) &&
            source.Split('/')[2] == target.Split('/')[2];
        if (source.EndsWith(".Application.csproj", StringComparison.Ordinal))
        {
            return sameService && target.EndsWith(".Domain.csproj", StringComparison.Ordinal);
        }

        if (target.StartsWith(servicesDirectory, StringComparison.Ordinal))
        {
            if (source.EndsWith(".Infrastructure.csproj", StringComparison.Ordinal))
            {
                return sameService && (target.EndsWith(".Domain.csproj", StringComparison.Ordinal) ||
                    target.EndsWith(".Application.csproj", StringComparison.Ordinal));
            }

            if (source.EndsWith(".Api.csproj", StringComparison.Ordinal))
            {
                return sameService && (target.EndsWith(".Application.csproj", StringComparison.Ordinal) ||
                    target.EndsWith(".Infrastructure.csproj", StringComparison.Ordinal));
            }

            return sameService;
        }

        return targetArea is "src" or "samples";
    }
}
