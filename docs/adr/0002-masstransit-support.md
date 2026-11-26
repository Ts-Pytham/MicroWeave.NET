# ADR 0002 · MassTransit version and end of support

## Context

MicroWeave.NET needs RabbitMQ messaging, EF Core Bus Outbox and Consumer Outbox, and a durable saga in the reference system. MassTransit 8 remains available under its original open-source license. [Massient's licensing FAQ](https://massient.com/) gives December 31, 2026 as the end of support for version 8 and requires a license for version 9 and later.

## Decision

Use MassTransit `8.5.12` as the initial baseline when the messaging adapter is implemented. Keep the MassTransit transports, EF integration, and test framework on the same patch. Keep MassTransit types in infrastructure so applications use transport-neutral interfaces. Record the support deadline in the main README and surface it in the generated documentation when the templates ship.

Review v8 forks before public distribution. A candidate must show active maintenance, a process for security fixes, an acceptable license, and compatibility with the project's RabbitMQ and PostgreSQL test suite.

## Alternatives

Carry selected patches in a project-maintained fork, move the adapter to a maintained open-source messaging library, or adopt a later MassTransit version under its applicable license. Any replacement needs to satisfy the transactional and delivery behavior verified by the sample.

## Consequences

The planned baseline can run under Apache-2.0. At the end of upstream support, the project needs an explicit maintenance decision that addresses security updates and compatibility with future .NET, EF Core, PostgreSQL, and RabbitMQ updates.

## Trade-offs

Keeping v8 preserves an integration already familiar from OrderFlow. Maintaining or switching messaging infrastructure requires ongoing work and verification of recovery, retries, duplicates, and compensation.
