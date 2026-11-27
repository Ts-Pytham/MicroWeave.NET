# MicroWeave.Gateway

Shared middleware and service discovery for .NET 10 ASP.NET Core gateways using Ocelot.

- `CorrelationMiddleware` forwards a single valid, nonempty `X-Correlation-Id` GUID or generates one. It returns the same ID in the response and adds it to the logging scope. Register it before rate limiting and proxying to include rejected requests.
- `AspireServiceDiscoveryProvider` resolves Ocelot destinations from Aspire's `services:{resource}:http` configuration. Set `Gateway:Services:{serviceName}` to a list of Aspire resource names to group replicas; otherwise, the Ocelot service name is used as the resource name. Its `ReadServices` method can also verify that routes have configured destinations.
- `AddAspireServiceDiscoveryReadinessCheck` registers the shared `downstream-configuration` check. It requires every configured Ocelot route to resolve to at least one valid Aspire HTTP destination and accepts the host's readiness tag.

The package does not configure routes, quotas, or health-check endpoints. See the [Gateway ADR](../../docs/adr/0008-gateway-and-http-resilience.md) for the reference setup.
