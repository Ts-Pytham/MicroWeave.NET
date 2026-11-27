# BlueprintSystem

Install .NET SDK 10.0.404 and start Docker. The template populates `packages/` with Core, the MassTransit adapter, ServiceDefaults, and `MicroWeave.Gateway`. The Gateway project owns routing and uses the package for HTTP correlation and Aspire service discovery. Run from the solution root.

```sh
dotnet restore BlueprintSystem.slnx
dotnet build BlueprintSystem.slnx -c Release
dotnet test --solution BlueprintSystem.slnx --no-build --no-restore -c Release --max-parallel-test-modules 2
dotnet run --project AppHost/BlueprintSystem.AppHost.csproj
```

Use the Gateway URL shown by Aspire. The Starter example implements `PUT /api/starter/entries/{id}` with a JSON body such as `{"value":"example"}` and `GET` at the same path. Repeating the same ID and value succeeds. A different value for the same ID returns `409`. The API exposes `/alive` and `/health`. OpenAPI is available on the API directly in Development.

## Add a service

Integrated modules restore the MicroWeave packages from this solution's `packages/` feed and inherit its versions from `Directory.Packages.props`.

Choose a unique PascalCase name, optionally with dot-separated PascalCase segments. The resource key is the lowercase name with dots replaced by hyphens. Use a key of at most 40 characters. Reserve `starter`, `gateway`, `postgres`, `rabbitmq`, and names used by existing resources or their migration and database jobs.

```sh
dotnet new microweave-service --name Catalog --layout integrated --output .
dotnet sln BlueprintSystem.slnx add services/Catalog/*/*.csproj
```

On shells that leave wildcards unexpanded, supply the seven project paths explicitly or pass the paths returned by your shell's file listing. Add the following object to the `Modules` array in `services.json`.

```json
{ "Project": "Catalog", "Resource": "catalog" }
```

AppHost creates a PostgreSQL database for the module, runs that module's migrations, and attaches RabbitMQ. Gateway reads the same manifest to register the routes. Restart AppHost after modifying the manifest and check `/api/catalog/entries/{id}` through Gateway.

## Customize delivery

The service already registers the EF Core Inbox, Bus Outbox and Consumer Outbox. Add versioned integration contracts, register consumers in infrastructure and publish through the scoped publisher within the same database transaction as the business write. Keep durable business keys alongside transport deduplication. Add workflow state, timeouts, and compensation only when the business flow needs them. Configure bounded Polly retries in typed clients for safe reads. Gateway applies a timeout, circuit breaker and local rate limit.

MassTransit 8.5.12 is the Apache-2.0 baseline. Upstream support for MassTransit 8 ends December 31, 2026. Evaluate maintained forks or a supported replacement before a public deployment.
