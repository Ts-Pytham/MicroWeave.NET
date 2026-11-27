# ADR 0006 · Transactional messaging with PostgreSQL and RabbitMQ

## Context

Orders needs to persist an order and its integration event together. Inventory and Payments need to handle commands that may be delivered more than once. Each service owns its data and transactions.

## Decision

The sample consumes the locally packed `MicroWeave.Messaging.MassTransit` adapter using the version in the [MassTransit support decision](0002-masstransit-support.md). Infrastructure maps versioned integration DTOs to application requests. Domain and Application keep their existing dependencies.

- The Orders store calls a scoped publisher before its EF Core save. PostgreSQL commits the order, HTTP idempotency key and Bus Outbox together. The outbox dispatcher sends committed rows to RabbitMQ.
- Inventory and Payments use the Consumer Outbox with PostgreSQL locking. The same transaction contains the Inbox, business writes and result events. Inventory takes its reservation and stock locks in that transaction. On the HTTP path Inventory opens its own transaction.
- The Inbox deduplicates the incoming `MessageId` for 30 minutes. The HTTP idempotency key, reservation order ID and payment order ID continue to guard business operations. A new message with the same business key can produce another outcome event while preserving the stored operation.
- The adapter retries transient PostgreSQL failures twice, after 200 ms and 500 ms. MassTransit routes unhandled failures to the endpoint's `_error` queue and publishes `Fault<T>` by default. Expected application rejections carry an error code in the outcome event.
- Producers publish events and send commands to the owning endpoint. A subscriber's queue and binding must exist before publishing events it needs to receive. `CorrelationId` groups related messages, `MessageId` identifies a transport message, and `TraceId` is used by OpenTelemetry.

## Alternatives

Direct publication after the database commit leaves a failure window before RabbitMQ receives the event. An in-memory outbox can discard messages on rollback but loses pending messages if the process exits. A custom delivery table and worker would duplicate the provider's transaction and dispatch support.

## Consequences

Delivery is at least once. The dispatcher can resume when the API restarts against the same PostgreSQL database. Consumer and business deduplication cover different replay cases and remain necessary. Aspire's local containers are disposable. Deployments need persistent data and subscriptions with a lifetime appropriate to their recovery requirements.

The [order workflow decision](0007-order-workflow.md) builds on this design with Saga coordination, compensation and persisted deadlines.
