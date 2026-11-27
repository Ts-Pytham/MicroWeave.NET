# BlueprintService

Install .NET SDK 10.0.404 and start Docker for the tests. The template populates `packages/` with Core, the MassTransit adapter, and ServiceDefaults. `Directory.Packages.props` selects the versions NuGet restores from that feed.

```sh
dotnet restore BlueprintService.slnx
dotnet build BlueprintService.slnx -c Release
dotnet test --solution BlueprintService.slnx --no-build --no-restore -c Release --max-parallel-test-modules 2
```

To run directly, provision a PostgreSQL database and RabbitMQ. Set `ConnectionStrings__Database` and `ConnectionStrings__RabbitMq` in the process environment. Apply the service's migrations and then start the API.

```sh
dotnet run --project services/BlueprintService/BlueprintService.Api -- --migrate-only=true
dotnet run --project services/BlueprintService/BlueprintService.Api
```

Use `/alive` and `/health` to check liveness and readiness. The example exposes `PUT` and `GET` on `/api/blueprint-service/entries/{id}`. Reuse an entry ID with the same value for an idempotent replay.

The EF Core context maps MassTransit's Inbox and Outbox tables. Register consumers in infrastructure and publish through the scoped publisher in the same transaction as the business change. Add durable business keys for each operation that may be repeated.

MassTransit 8.5.12 is the Apache-2.0 baseline. Upstream support for MassTransit 8 ends December 31, 2026. Evaluate maintained forks or a supported replacement before a public deployment.
