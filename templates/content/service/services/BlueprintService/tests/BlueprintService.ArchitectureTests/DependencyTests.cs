using BlueprintService.Domain;
using FluentAssertions;

namespace BlueprintService.ArchitectureTests;

public sealed class DependencyTests
{
    [Fact]
    public void Domain_RemainsIndependentOfInfrastructure()
    {
        typeof(Entry).Assembly.GetReferencedAssemblies()
            .Should().OnlyContain(reference => reference.Name!.StartsWith("System.", StringComparison.Ordinal));
    }
}
