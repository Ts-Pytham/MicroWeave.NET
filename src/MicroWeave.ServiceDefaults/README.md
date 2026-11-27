# MicroWeave.ServiceDefaults

MicroWeave.ServiceDefaults configures OpenTelemetry and health endpoints for .NET 10 ASP.NET Core hosts. Gateways and APIs reference it at their composition roots. It can run with Aspire or with OTLP settings supplied by the deployment environment.

```csharp
using MicroWeave.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var app = builder.Build();
app.MapServiceHealth();
app.Run();
```

`/alive` runs checks tagged `live`, including the built-in `self` check. `/health` runs checks tagged `ServiceDefaultsExtensions.ReadinessTag`. Register each dependency check in the host that owns it.

The defaults collect structured logs, ASP.NET Core and HTTP client metrics and traces, runtime metrics, and MassTransit and Npgsql telemetry. HTTP server traces exclude `/alive` and `/health`. Set `OTEL_EXPORTER_OTLP_ENDPOINT` to enable export and `OTEL_SERVICE_NAME` to override the application name reported to the collector.
