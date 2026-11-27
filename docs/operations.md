# Build, verify, and run the sample

Aspire is the normal development entry point. Use the [sample guide](../samples/README.md#run-with-aspire) to prepare the local packages, start the AppHost, and find the gateway URL. The [architecture guide](architecture.md) describes the services and request paths.

## Continuous integration

The [GitHub Actions workflow](../.github/workflows/ci.yml) runs for pull requests, pushes to `main`, and manual dispatches. On Ubuntu it packs Core, the MassTransit adapter, ServiceDefaults, and Gateway, restores the solution with NuGet audit for direct and transitive dependencies, verifies formatting, builds with analyzers, and runs the xUnit and FluentAssertions suite. Compiler and restore warnings are treated as errors by the solution. CI limits the suite to two concurrent test modules to bound Docker startup load. The workflow then builds the four runtime images and runs the explicit published-image test.

The `sample-test-reports` artifact collects TRX, per-module Cobertura XML from the unit tests, and the NuGet audit report. Coverage runs separately so the architecture tests can inspect the original assembly references. The Aspire scenarios, published-image test, and template verification are reported in TRX. The template check installs the local package and builds and runs both generated solutions in a temporary directory. [Template installation and verification](../templates/README.md) · [Coverlet for Microsoft.Testing.Platform](https://www.nuget.org/packages/coverlet.MTP/10.1.1).

To reproduce the reporting step after a Release build:

```sh
dotnet test --solution MicroWeave.NET.slnx -c Release --no-build --no-restore \
  --max-parallel-test-modules 2 \
  --results-directory artifacts/test-results --results-directory-layout per-module -- --report-trx
dotnet test --test-modules 'tests/**/bin/Release/net10.0/*UnitTests.dll' \
  --results-directory artifacts/coverage --results-directory-layout per-module -- \
  --coverlet --coverlet-output-format cobertura --coverlet-include '[MicroWeave*]*'
```

## Runtime images

Build from the root of the repository. The Dockerfile packs Core, the messaging adapter, ServiceDefaults, and Gateway in a shared SDK stage. Each publish stage produces a separate application, and the runtime stages use the ASP.NET image, port 8080, and the built-in unprivileged user.

```sh
for target in gateway orders inventory payments; do
  docker build --target "$target" --tag "microweave/$target:local" .
done
```

PowerShell 7 can exercise the images after the repository's [Release build](../README.md#build-and-test).

```powershell
pwsh -File eng/Test-SampleImages.ps1 -ImageTag local
```

The smoke script creates an isolated Docker network with PostgreSQL and RabbitMQ, applies migrations with the three API images, starts the containers, and runs a FluentAssertions test through the gateway. It checks confirmation, the payment record, and the remaining stock. On failure the script prints the logs of its containers. It then removes the containers and the temporary network.

## Deployment settings

| Container | Required settings |
| --- | --- |
| Orders | `ConnectionStrings__Orders`, `ConnectionStrings__RabbitMq`, and `services__inventory__http__0` for the availability query |
| Inventory | `ConnectionStrings__Inventory` and `ConnectionStrings__RabbitMq` |
| Payments | `ConnectionStrings__Payments` and `ConnectionStrings__RabbitMq` |
| Gateway | `services__orders__http__0`, `services__inventory__http__0`, and `services__payments__http__0`. Add `services__inventory-replica__http__0` to include the second Inventory instance. |

Provision the service databases and run each API image as a one-off job with `--migrate-only=true` before starting replicas. Provide credentials via the deployment environment. Send traffic to the gateway after the services are ready. `/alive` is a process probe. API `/health` checks the database and bus, while gateway `/health` checks discovery configuration. Set `OTEL_EXPORTER_OTLP_ENDPOINT` to send telemetry to a collector outside AppHost.

## Operational boundaries

The sample uses a simulated payment provider, local HTTP, and a gateway rate limit held in process memory. A public deployment needs authentication, TLS, durable database and broker storage, and an explicit approach to distributed quotas. The broker, business database, and outbox have separate recovery responsibilities. For example, a restarted service can resume committed outbox rows from the same database. The [gateway ADR](adr/0008-gateway-and-http-resilience.md) and [workflow ADR](adr/0007-order-workflow.md) describe current failure behavior.
