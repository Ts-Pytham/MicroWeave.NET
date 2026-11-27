# Packaging and distribution

`0.1.0` is the first release candidate. Build and verify it from a clean checkout, or use the `nuget-packages` artifact from a successful CI run. Publishing is an explicit maintainer action.

| Package | Purpose |
| --- | --- |
| `MicroWeave.Core` | Application contracts, results, and errors. Uses the .NET base class library. |
| `MicroWeave.Messaging.MassTransit` | RabbitMQ transport and EF Core Bus Outbox, Consumer Outbox, and Inbox with PostgreSQL. |
| `MicroWeave.ServiceDefaults` | Shared OpenTelemetry instrumentation and ASP.NET Core health endpoints. |
| `MicroWeave.Gateway` | Correlation, Aspire discovery and configuration readiness for Ocelot hosts. |
| `MicroWeave.Templates` | Installs the `microweave` and `microweave-service` .NET CLI templates. |

## Compatibility

| Area | Candidate baseline |
| --- | --- |
| SDK and runtime | Build and generate with .NET SDK `10.0.404` or a later patch in the `10.0.4xx` feature band. Libraries target `net10.0`. Web hosts require ASP.NET Core 10. |
| Orchestration and routing | Aspire `17.0.0` and Ocelot `25.0.3`. Standalone services can be run directly with their own PostgreSQL and RabbitMQ connections. |
| Persistence and messaging | EF Core `10.0.15`, Npgsql EF provider `10.0.3`, MassTransit `8.5.12`, PostgreSQL `17.12`, and RabbitMQ `4.4` in the container tests. |
| Tooling | PowerShell 7 for packaging, Docker with Linux containers for the infrastructure tests, and the Aspire CLI and bundle for local orchestration. |

The five packages share one SemVer release version. Update `MicroWeaveVersion` in [MicroWeave.Version.props](../templates/content/shared/MicroWeave.Version.props), record the changes in the changelog, and run `pwsh -File ./eng/Prepare-Packages.ps1`. The sample and template take their MicroWeave package versions from that file. Before `1.0.0`, use patches for compatible fixes and document compatibility breaks in minor releases. [Changelog](../CHANGELOG.md)

## Install and upgrade

Install `MicroWeave.Templates` from the built `.nupkg` today. After public indexing, install the same version by ID. A new system or standalone service receives its own `packages/` directory, while an integrated module uses the system's directory. The `MicroWeave.*` mapping keeps the bundled dependencies on that feed and restores third-party packages from NuGet.org. [Installation and generation commands](../templates/README.md)

To consume a published library independently, run a command such as `dotnet add package MicroWeave.Core --version 0.1.0` in the consuming project. In a project that uses Central Package Management, add the version to `Directory.Packages.props` and the `PackageReference` to the project. If you choose NuGet.org for libraries in a generated solution, explicitly move the relevant package source mappings to NuGet.org. [NuGet package source mapping](https://learn.microsoft.com/en-us/nuget/consume-packages/package-source-mapping)

### Upgrade an existing project

1. Read the changelog and install the target template version. Generate a fresh solution in a temporary directory and compare the layout and central versions with your project.
2. Add the target libraries to your project's feed, then update `MicroWeave.Version.props` in the generated solution. For solutions generated before the shared version file, update the MicroWeave entries in `Directory.Packages.props`. Merge the source and configuration changes you need, including any documented `services.json` changes. Installing a template updates future generation. Existing files are yours to migrate.
3. Restore, build and test in Release. For changes that affect persistence, review and apply the service migrations to a test database before deploying them.

## License review

All five `.nuspec` files declare Apache-2.0. The template includes MicroWeave's [LICENSE](../LICENSE) in generated solutions and bundles only MicroWeave runtime `.nupkg` files. Third-party packages are restored separately and retain their upstream terms. The main release dependencies were checked against their NuGet package declarations and included license files.

| Dependency group | Upstream terms |
| --- | --- |
| MassTransit `8.5.12` and OpenTelemetry | Apache-2.0 |
| Aspire, EF Core, and Ocelot | MIT |
| Npgsql and the PostgreSQL EF provider | PostgreSQL License |
| `RabbitMQ.Client` | `Apache-2.0 OR MPL-2.0` |
| FluentAssertions `7.2.2` and Testcontainers | Apache-2.0 and MIT, respectively |

The resolved graph also includes license terms from transitive packages such as `IPAddressRange` under MPL-2.0. If you redistribute binaries or images, review the applicable third-party license and notice files for that output. MassTransit v8 upstream support ends **December 31, 2026**. [Massient FAQ](https://massient.com/) · [MassTransit support decision](adr/0002-masstransit-support.md)

## Publication

Packages are published from the validated CI artifact through an explicitly approved GitHub Actions workflow. Publishing is a maintainer-only operation.
