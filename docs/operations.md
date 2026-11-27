# Build, verify, and run the sample

Aspire is the normal development entry point. Use the [sample guide](../samples/README.md#run-with-aspire) to prepare the local packages, start the AppHost, and find the gateway URL. The [architecture guide](architecture.md) describes the services and request paths.

## Continuous integration

The [GitHub Actions workflow](../.github/workflows/ci.yml) validates formatting, audited restore, the Release build and test suite, generated templates, and Linux runtime images. It also uploads test and audit reports and the verified package artifacts. See the [template verification guide](../templates/README.md) for what the generated-project checks cover.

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
