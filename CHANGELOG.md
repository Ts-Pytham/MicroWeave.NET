# Changelog

## 0.1.0 · Release candidate

- Added the .NET 10 application contracts and result types in `MicroWeave.Core`.
- Added `MicroWeave.Messaging.MassTransit` for RabbitMQ and PostgreSQL-backed transactional messaging. The reference system demonstrates order orchestration, compensation, idempotency, and recovery.
- Added `MicroWeave.ServiceDefaults` for health checks and OpenTelemetry, and `MicroWeave.Gateway` for Ocelot correlation, Aspire discovery, and downstream configuration readiness.
- Added the `microweave` and `microweave-service` CLI templates. System and standalone solutions receive a local package feed. Integrated modules join an existing system and inherit its feed and versions.
- Added a Release package verification script, artifact checksums, and CI validation of generated solutions outside the repository.

See the [compatibility baseline](docs/releases.md#compatibility) and [messaging support decision](docs/adr/0002-masstransit-support.md) before adopting the candidate.
