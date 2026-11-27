using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using FluentAssertions;

namespace MicroWeave.Templates.IntegrationTests;

public sealed class TemplateTests
{
    private const string ServiceDefaultsPackage = "MicroWeave.ServiceDefaults";
    private const string GatewayPackage = "MicroWeave.Gateway";

    [Fact(Explicit = true)]
    public async Task PackedTemplates_GenerateStandaloneAndIntegratedServicesOutsideTheRepository()
    {
        var repository = typeof(TemplateTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "RepositoryRoot").Value!;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(12));
        var directory = Directory.CreateTempSubdirectory("microweave-templates-").FullName;
        var cli = new IsolatedDotnet(directory, "template", deadline.Token);
        try
        {
            File.Copy(Path.Combine(repository, "global.json"), Path.Combine(directory, "global.json"));
            var packages = Path.Combine(repository, "artifacts", "packages");
            var templateProject = XDocument.Load(Path.Combine(repository, "templates", "MicroWeave.Templates.csproj"));
            var templateVersion = templateProject.Descendants("Version").Single().Value;
            var template = Path.Combine(packages, $"MicroWeave.Templates.{templateVersion}.nupkg");
            File.Exists(template).Should().BeTrue("eng/Prepare-Packages.ps1 prepares the release artifact before testing");
            await cli.RunAsync(directory, "new", "install", template);

            var standalone = Path.Combine(directory, "standalone");
            var system = Path.Combine(directory, "system");
            await cli.RunAsync(directory, "new", "microweave-service", "--name", "Warehouse", "--output", standalone,
                "--layout", "standalone");
            await cli.RunAsync(directory, "new", "microweave", "--name", "Northwind.Platform", "--output", system);
            var manifest = Path.Combine(system, "services.json");
            var original = await File.ReadAllTextAsync(manifest, deadline.Token);
            var systemVersions = Path.Combine(system, "Directory.Packages.props");
            var originalVersions = await File.ReadAllTextAsync(systemVersions, deadline.Token);

            var invalid = await cli.ExecuteAsync(directory, "new", "microweave-service", "--name", "Invalid",
                "--output", Path.Combine(directory, "invalid"), "--layout", "other");
            invalid.ExitCode.Should().NotBe(0);
            await cli.RunAsync(directory, "new", "microweave-service", "--name", "Billing.Tools", "--output", system,
                "--layout", "integrated");
            (await File.ReadAllTextAsync(manifest, deadline.Token)).Should().Be(original);
            (await File.ReadAllTextAsync(systemVersions, deadline.Token)).Should().Be(originalVersions);
            File.Exists(Path.Combine(system, "Billing.Tools.slnx")).Should().BeFalse();
            var program = Path.Combine(system, "services", "Billing.Tools", "Billing.Tools.Api", "Program.cs");
            var generated = await File.ReadAllTextAsync(program, deadline.Token);
            generated.Should().Contain("using Billing.Tools");
            generated.Should().Contain("/api/billing-tools/entries");
            var collision = await cli.ExecuteAsync(directory, "new", "microweave-service", "--name", "Billing.Tools",
                "--output", system, "--layout", "integrated");
            collision.ExitCode.Should().NotBe(0);
            (await File.ReadAllTextAsync(program, deadline.Token)).Should().Be(generated);

            var projects = Directory.GetFiles(Path.Combine(system, "services", "Billing.Tools"), "*.csproj",
                SearchOption.AllDirectories);
            projects.Should().HaveCount(7);
            await cli.RunAsync(system, ["sln", "Northwind.Platform.slnx", "add", .. projects]);
            var config = JsonNode.Parse(original)!.AsObject();
            config["Modules"]!.AsArray().Add(new JsonObject { ["Project"] = "Billing.Tools", ["Resource"] = "billing-tools" });
            await File.WriteAllTextAsync(manifest, config.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), deadline.Token);

            ValidateGeneratedFiles(standalone, repository);
            ValidateGeneratedFiles(system, repository);
            var defaultsVersion = ReadPackageVersion(repository, ServiceDefaultsPackage);
            var gatewayVersion = ReadPackageVersion(repository, GatewayPackage);
            ReadPackageVersion(standalone, ServiceDefaultsPackage).Should().Be(defaultsVersion);
            ReadPackageVersion(system, ServiceDefaultsPackage).Should().Be(defaultsVersion);
            ReadPackageVersion(system, GatewayPackage).Should().Be(gatewayVersion);
            var servicePackages = new[] { "MicroWeave.Core", "MicroWeave.Messaging.MassTransit", ServiceDefaultsPackage }
                .Select(package => $"{package}.{ReadPackageVersion(repository, package)}.nupkg").ToArray();
            await ValidateBundledPackagesAsync(standalone, packages, servicePackages, deadline.Token);
            await ValidateBundledPackagesAsync(system, packages,
                [.. servicePackages, $"{GatewayPackage}.{gatewayVersion}.nupkg"], deadline.Token);

            var standaloneCli = new IsolatedDotnet(directory, "standalone", deadline.Token);
            var systemCli = new IsolatedDotnet(directory, "system", deadline.Token);
            await BuildSolutionAsync(standaloneCli, standalone, "Warehouse.slnx");
            await BuildSolutionAsync(systemCli, system, "Northwind.Platform.slnx");
            ValidateServiceDefaultsRestore(standalone, defaultsVersion, expectedHosts: 1);
            ValidateServiceDefaultsRestore(system, defaultsVersion, expectedHosts: 3);
            var gateway = Directory.GetFiles(Path.Combine(system, "Gateway"), "*.csproj").Single();
            ValidatePackageRestore(gateway, GatewayPackage, gatewayVersion);
            await TestSolutionAsync(standaloneCli, standalone, "Warehouse.slnx");
            await TestSolutionAsync(systemCli, system, "Northwind.Platform.slnx");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string ReadPackageVersion(string directory, string packageId) =>
        XDocument.Load(Path.Combine(directory, "Directory.Packages.props")).Descendants("PackageVersion")
            .Single(package => (string?)package.Attribute("Include") == packageId)
            .Attribute("Version")!.Value;

    private static async Task ValidateBundledPackagesAsync(string directory, string packages, string[] packageNames,
        CancellationToken cancellationToken)
    {
        var destination = Path.Combine(directory, "packages");
        Directory.GetFiles(directory, "*.nupkg", SearchOption.AllDirectories)
            .Should().BeEquivalentTo(packageNames.Select(package => Path.Combine(destination, package)));
        foreach (var package in packageNames)
        {
            var generatedPackage = Path.Combine(destination, package);
            var original = await File.ReadAllBytesAsync(Path.Combine(packages, package), cancellationToken);
            var bundled = await File.ReadAllBytesAsync(generatedPackage, cancellationToken);
            SHA256.HashData(bundled).Should().Equal(SHA256.HashData(original));
        }
    }

    private static void ValidateServiceDefaultsRestore(string directory, string version, int expectedHosts)
    {
        var hosts = Directory.GetFiles(directory, "*.csproj", SearchOption.AllDirectories)
            .Where(project => project.EndsWith(".Api.csproj", StringComparison.Ordinal) ||
                project.EndsWith(".Gateway.csproj", StringComparison.Ordinal)).ToArray();
        hosts.Should().HaveCount(expectedHosts);
        foreach (var project in hosts)
        {
            ValidatePackageRestore(project, ServiceDefaultsPackage, version);
        }
    }

    private static void ValidatePackageRestore(string project, string packageId, string version)
    {
        XDocument.Load(project).Descendants("PackageReference")
            .Should().ContainSingle(reference => (string?)reference.Attribute("Include") == packageId);
        var assetsPath = Path.Combine(Path.GetDirectoryName(project)!, "obj", "project.assets.json");
        using var assets = JsonDocument.Parse(File.ReadAllText(assetsPath));
        var library = assets.RootElement.GetProperty("libraries").GetProperty($"{packageId}/{version}");
        library.GetProperty("type").GetString().Should().Be("package");
    }

    private static async Task BuildSolutionAsync(IsolatedDotnet cli, string directory, string solution)
    {
        await cli.RunAsync(directory, "restore", solution, "--configfile", "NuGet.Config");
        await cli.RunAsync(directory, "build", solution, "-c", "Release", "--no-restore", "-maxcpucount:3");
    }

    private static Task TestSolutionAsync(IsolatedDotnet cli, string directory, string solution) =>
        cli.RunAsync(directory, "test", "--solution", solution, "-c", "Release", "--no-build", "--no-restore",
            "--max-parallel-test-modules", "2");

    private static void ValidateGeneratedFiles(string directory, string repository)
    {
        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            if (Path.GetExtension(file) == ".nupkg")
            {
                continue;
            }

            var text = File.ReadAllText(file);
            text.Replace('\\', '/').Should().NotContain(repository.Replace('\\', '/'));
            text.Should().NotContain("MicroWeave.Samples").And.NotContain("OrderCreatedV1")
                .And.NotContain("BlueprintService").And.NotContain("BlueprintSystem")
                .And.NotContain("class ServiceDefaultsExtensions").And.NotContain("ServiceDefaults.csproj")
                .And.NotContain("class CorrelationMiddleware").And.NotContain("class AspireServiceDiscoveryProvider");
            if (Path.GetExtension(file) != ".csproj")
            {
                continue;
            }

            foreach (var reference in XDocument.Load(file).Descendants("ProjectReference"))
            {
                var include = (string)reference.Attribute("Include")!;
                Path.IsPathRooted(include).Should().BeFalse("the generated project reference must be relative");
                var target = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, include));
                Path.GetRelativePath(directory, target).Should().NotStartWith("..");
                File.Exists(target).Should().BeTrue("the generated project reference must resolve to {0}", target);
            }
        }
    }
}
