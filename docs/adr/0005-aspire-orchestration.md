# ADR 0005 · Aspire orchestration and startup readiness

## Context

The three sample APIs operate on separate PostgreSQL databases and need their EF Core migrations applied before they handle requests. Local development also needs a single place to inspect service health, traces, structured logs, and metrics.

## Decision

Use an Aspire 17 AppHost with one local PostgreSQL 17.12 container and three named databases. Use Aspire references to inject each service's existing connection string key. Register each API project twice in the resource graph, once as a migration job with `--migrate-only=true` and once as an HTTP service. Each migration job waits for its database. Each HTTP service waits for its own migration job to exit successfully.

Provision RabbitMQ as an independent AppHost resource with the Aspire hosting integration's default username, generated password, and health check. The APIs will reference the broker as each adds messaging.

Share ServiceDefaults across the sample APIs. Configure OpenTelemetry for HTTP and Npgsql with OTLP export when a collector endpoint is configured. Treat `/alive` as process liveness and `/health` as readiness, including a PostgreSQL connection check. Keep the dashboard and local launch profile on loopback.

## Alternatives

Running migrations on API startup would make each replica responsible for a schema change. A single migration project referencing all Infrastructure projects would centralize startup, while coupling the migration step to all service schemas. Per-service jobs reuse the existing configuration and can later run as independent deployment steps.

## Consequences

Aspire provides dynamic API URLs and keeps development resources together in the dashboard. The database container uses the session lifetime, so development data is disposable. Service runtime health can change independently of the migration job result.

## Trade-offs

A full AppHost run needs Docker and the Aspire CLI bundle. The APIs retain their standalone startup path for individual debugging and deployment.
