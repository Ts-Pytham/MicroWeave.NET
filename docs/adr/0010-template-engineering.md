# ADR 0010 · Package reusable system and service templates

## Context

The reference system validates the architecture with three services. Consumers need a clean starting point that builds outside this repository and leaves business rules to the generated project.

## Decision

Ship `microweave` and `microweave-service` in one .NET Template Engine package. Pack the same service sources for both entry points. The system generates one `Starter` module. The standalone service adds its own solution and explicit NuGet sources. The integrated layout uses the host system's shared files and generates only the module.

In a generated system, `services.json` identifies the project and resource name of each module. AppHost uses the manifest to provision the module's database, run migrations and attach RabbitMQ. Gateway uses it to register the matching route. Adding a module also requires adding its projects to the solution.

Distribute the generated source as a starting point and restore Core, the MassTransit adapter, and ServiceDefaults with package references. The template package bundles the versions declared in the generated package configuration. The system and standalone templates copy those packages into a local feed, and the integrated layout uses the host solution's feed. Run the packaged templates in an isolated CLI home and separate restore caches during CI.

`MicroWeave.ServiceDefaults` is a .NET 10 ASP.NET Core package that centralizes telemetry and health endpoint conventions for the sample and generated hosts. The package owns OpenTelemetry and Npgsql instrumentation dependencies. Each host registers its dependency checks and configures its OTLP endpoint. Consumers receive updates to the shared implementation through package versions.

The system template also bundles `MicroWeave.Gateway`, the same package the sample uses for HTTP correlation and Aspire discovery in Ocelot. Gateway routes remain editable in the generated solution. Standalone services do not need the package.

## Alternatives

Duplicating the service sources would let the two generation paths drift. An installer script could add modules automatically, but it would need to resolve conflicts against files a user might have edited. A shared manifest keeps the integration steps explicit and exercises the generated configuration directly.

## Consequences

Each generated service owns its migrations, API and tests. The included entry operation demonstrates persistence and idempotent HTTP requests. The generated system provides gateway resilience and messaging infrastructure for consumers to extend. Updating the local package versions is a release concern. See the [installation and generation instructions](../../templates/README.md).
