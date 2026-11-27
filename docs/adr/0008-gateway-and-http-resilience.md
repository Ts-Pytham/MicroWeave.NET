# ADR 0008 · Gateway discovery and HTTP resilience

## Context

The reference system needs an HTTP entry point across Orders, Inventory, and Payments. Aspire assigns ports at startup. The gateway should distribute Inventory reads across two running instances and handle downstream failures. Orders also needs a read-only stock availability query for callers.

## Decision

Use Ocelot 25.0.3 with an explicit method and path allowlist. A service discovery provider resolves the `services:{resource}:http:{index}` configuration populated by Aspire references. It reads both named Inventory resources into one Ocelot pool, with one dynamic address per process. Both processes share Inventory's database, migration job and RabbitMQ queues. Ocelot selects a destination using Round Robin. [Aspire references](https://aspire.dev/app-host/resource-naming/) · [Ocelot service discovery](https://ocelot.readthedocs.io/en/25.0/features/servicediscovery.html).

Set a six-second downstream timeout and a circuit breaker that opens for three seconds after three consecutive failures. The gateway forwards writes once. It uses an in-process fixed window of 240 API requests per minute per remote IP, rejects excess requests with `429`, and sends `Retry-After`. Health probes bypass the quota. Gateway readiness checks that the routes have configured destinations. [Ocelot quality of service](https://ocelot.readthedocs.io/en/25.0/features/qualityofservice.html).

The gateway accepts a single nonempty GUID in `X-Correlation-Id` or generates a value. It forwards and returns that ID and records it in its log scope. OpenTelemetry propagates the W3C trace independently.

The sample and generated gateways consume `MicroWeave.Gateway` for HTTP correlation, Aspire service discovery, and the readiness check that verifies every configured route has at least one destination. Each host still defines its own routes, selects its readiness tag, and configures its middleware pipeline.

Orders exposes a separate availability query and calls Inventory through a typed `HttpClient` using Aspire's service discovery. Its Polly pipeline uses one-second attempts, a four-second total budget and up to two exponential retries with jitter. The pipeline includes a circuit breaker and disables retries for unsafe HTTP methods. An unavailable dependency becomes a `503`, while missing stock remains a `404`.

## Alternatives

Aspire's shared proxy endpoint could distribute requests to replicas itself. Independent resource endpoints let Ocelot observe and balance the two addresses directly. Hardcoded routes would tie the gateway to local ports. Retrying at both layers would multiply downstream load and could replay writes.

## Consequences

The local sample uses HTTP and topology injected by AppHost. Configured destinations remain in the pool through downstream failures. The quota is local to a gateway process and uses the immediate peer IP. A horizontally scaled public deployment needs its own authentication, TLS, trusted proxy configuration and quota strategy.
