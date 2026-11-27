# MicroWeave.NET

MicroWeave.NET is an open-source .NET starter kit for distributed systems. It includes .NET CLI templates, reusable application and messaging packages, and an Orders, Inventory, and Payments reference system.

## What is available

The foundation targets .NET 10 LTS. `MicroWeave.Core` provides `IUseCase<TRequest, TResponse>`, `Result`, `Result<T>`, and typed errors. Orders, Inventory, and Payments each have Domain, Application, Infrastructure, and API projects with independent PostgreSQL migrations. Aspire AppHost starts Ocelot, the APIs, PostgreSQL, and RabbitMQ for local development. The sample runs a persisted order Saga and balances Inventory traffic across two processes. See [running the sample with Aspire](samples/README.md#run-with-aspire) and [gateway and HTTP resilience](samples/README.md#gateway-and-http-resilience).

Generate a full Aspire solution or an independent service with the local template package. [Install and use the templates](templates/README.md). See the [architecture diagrams](docs/architecture.md) for service boundaries and message delivery and the [operations guide](docs/operations.md) for CI and runtime images.

## Service layers

Each reference service separates `Domain`, `Application`, `Infrastructure`, and `Api`. `Domain` owns business invariants and must not depend on databases, messaging, or external providers. `Application` owns use cases, validation, and ports; it depends on `Domain` and Core contracts, not on infrastructure technologies. `Infrastructure` implements those ports and contains technology-specific persistence, messaging, workflow coordination, and provider adapters. `Api` is the composition root for HTTP endpoints and wires `Application` and `Infrastructure` together.

Group Infrastructure source files by responsibility rather than leaving implementations in the project root: `Persistence/` for EF Core contexts, mappings, stores, persistence-only models, and migrations; `Messaging/` for transport registration and consumers; `Workflows/` for service-level orchestration; and `Providers/` for external provider adapters. Keep only the service's `DependencyInjection.cs` composition entry point at the Infrastructure root, and create only the category folders that service needs. See the [reference Infrastructure layout](samples/README.md#infrastructure-layout) for details.

## Build and test

Install the .NET SDK selected by `global.json`. The minimum SDK is `10.0.404`, with patch updates allowed within the `10.0.4xx` feature band. Run these commands from the solution root. The pack commands prepare the local feed used by the sample. `NuGet.Config` maps MicroWeave packages to that feed and other packages to NuGet.org.

```sh
mkdir -p artifacts/packages
dotnet pack src/MicroWeave.Core/MicroWeave.Core.csproj -c Release -o artifacts/packages
dotnet pack src/MicroWeave.Messaging.MassTransit/MicroWeave.Messaging.MassTransit.csproj -c Release -o artifacts/packages
dotnet pack src/MicroWeave.ServiceDefaults/MicroWeave.ServiceDefaults.csproj -c Release -o artifacts/packages
dotnet pack src/MicroWeave.Gateway/MicroWeave.Gateway.csproj -c Release -o artifacts/packages
dotnet restore MicroWeave.NET.slnx
dotnet build MicroWeave.NET.slnx --no-restore -c Release
dotnet test --solution MicroWeave.NET.slnx --no-build --no-restore -c Release
```

The tests use xUnit with Microsoft.Testing.Platform and FluentAssertions. Start a Docker-compatible runtime for the [PostgreSQL and RabbitMQ integration tests](samples/README.md#integration-tests). Run `dotnet format MicroWeave.NET.slnx --no-restore --verify-no-changes` after restoring. The [operations guide](docs/operations.md#continuous-integration) documents the CI checks and reports.

The solution includes the Aspire AppHost. Install the [Aspire CLI and its bundle](https://aspire.dev/get-started/install-cli/) for local orchestration and the AppHost integration test. The test checks routing, load balancing, and telemetry. It drives the Saga through Ocelot and verifies recovery across service restarts.

The test executables also support direct invocation in environments that restrict interprocess communication.

```sh
dotnet run --project tests/Core/MicroWeave.Core.UnitTests -c Release --no-build --no-restore
dotnet run --project tests/Core/MicroWeave.Core.ArchitectureTests -c Release --no-build --no-restore
dotnet run --project tests/Samples/Orders/MicroWeave.Samples.Orders.UnitTests -c Release --no-build --no-restore
dotnet run --project tests/Samples/Inventory/MicroWeave.Samples.Inventory.UnitTests -c Release --no-build --no-restore
dotnet run --project tests/Samples/Payments/MicroWeave.Samples.Payments.UnitTests -c Release --no-build --no-restore
```

For a direct integration run, use the same command with the corresponding `MicroWeave.Samples.<Service>.IntegrationTests` project.

## MassTransit support and licensing

The approved messaging baseline is MassTransit `8.5.12`, distributed under Apache-2.0. Massient states that **support for MassTransit 8 ends on December 31, 2026**. The existing open-source license continues to apply after that date. Upstream fixes and incident support must be treated as unavailable after end of support. Version 9 and later require a MassTransit license.

Before public distribution, the project will review maintained v8 forks and the feasibility of carrying patches or changing the messaging adapter. That review will cover security fixes, licensing, and compatibility with the RabbitMQ and PostgreSQL reliability tests. [Massient licensing FAQ](https://massient.com/) · [ADR 0002](docs/adr/0002-masstransit-support.md)

## Roadmap

The next increment verifies distribution, package licensing, installation, compatibility, and upgrades before preparing a release.

## License

MicroWeave.NET is licensed under [Apache-2.0](LICENSE). It permits copying, modification, redistribution, and commercial use, subject to the terms of the license. Third-party dependencies retain their own licenses.
