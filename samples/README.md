# Reference system

The sample implements Orders, Inventory, and Payments as separate APIs with Application and Domain layers and PostgreSQL persistence. Aspire brings up the three services, their databases, and a local RabbitMQ broker. Orders publishes a creation event. Inventory and Payments receive commands and publish their outcomes. The saga and the payment simulator are planned for later phases.

Each domain consumes `MicroWeave.Core` and each Infrastructure project consumes `MicroWeave.Messaging.MassTransit` from the repository's local NuGet feed. See the [build instructions](../README.md#build-and-test) to prepare the feed.

## Implemented domain rules

| Domain | Behavior |
| --- | --- |
| Orders | A new order starts `Pending`, has one line per product, and uses one currency for its total. Confirmation requires `InventoryReserved` and then `PaymentPending`. Unavailable stock causes immediate rejection. A declined payment leaves the order in `RejectionPending` until inventory is released. Cancellation waits for inventory release and, if payment was requested, confirmation of a refund or of no charge. |
| Inventory | Each order has one reservation. Reservation and release validate all lines before changing stock. While a reservation is held or rejected, repeating identical lines returns the recorded result. A different request for the same reservation conflicts. Release closes the reservation and prevents a late hold, including when release arrives before reserve. |
| Payments | Each order has one operation for a fixed amount and currency. The aggregate records one charge reference or decline reason, and one full refund after a charge. Repeated identical outcomes preserve the recorded state. `CancelWithoutCharge` records a confirmed no-charge outcome. A caller must resolve an uncertain provider outcome before calling it. |

The sample accepts positive monetary amounts with up to two fractional digits and currency codes of three uppercase ASCII letters. Inventory reservations and payments use the order ID as a business key. See [local transactions and concurrent writes](../docs/adr/0004-local-transactions.md) for the persistence guarantees.

## Run with Aspire

Start Docker and install the Aspire CLI 17 bundle. Prepare the local Core package and restore the solution as described in the [build instructions](../README.md#build-and-test). From the repository root, run:

```sh
dotnet run --project samples/AppHost/MicroWeave.Samples.AppHost
```

Open the dashboard URL printed in the terminal. The dashboard lists the three migration jobs, the API health states, their dynamic HTTP endpoints, and the RabbitMQ health state. The AppHost creates the three databases in one disposable PostgreSQL container. Each API starts after its corresponding migration job succeeds. Use the API resource links to send a request, then inspect Structured Logs, Traces, or Metrics and filter by the service. ServiceDefaults configures OTLP export for structured logs, runtime metrics, and HTTP and PostgreSQL telemetry. Runtime metrics can take one export interval to appear.

Use `/alive` to check process liveness and `/health` to check readiness, including access to the service's database. The local dashboard launch profile uses loopback HTTP and keeps the dashboard sign-in token. See the [Aspire orchestration decision](../docs/adr/0005-aspire-orchestration.md).

## Run the reference services

Provision `microweave_orders`, `microweave_inventory`, and `microweave_payments` on PostgreSQL and a RabbitMQ broker. Configure the corresponding `ConnectionStrings__Orders`, `ConnectionStrings__Inventory`, and `ConnectionStrings__Payments` database settings. Set `ConnectionStrings__RabbitMq` to the broker's AMQP URI with credentials for the intended virtual host. Use environment variables or development secrets. Apply migrations before starting service instances. The following example uses Orders from the repository root in PowerShell.

```powershell
dotnet tool restore
$env:ConnectionStrings__Orders = '<connection string for microweave_orders>'
$env:ConnectionStrings__RabbitMq = '<AMQP URI for the local broker>'
dotnet ef database update `
  --project samples/Services/Orders/MicroWeave.Samples.Orders.Infrastructure `
  --startup-project samples/Services/Orders/MicroWeave.Samples.Orders.Api
dotnet run --project samples/Services/Orders/MicroWeave.Samples.Orders.Api
```

Repeat with `Inventory` and `Payments`, using a separate `ASPNETCORE_URLS` value for each concurrent API process. The APIs serve `/openapi/v1.json` in Development. These local workflows assume a controlled development environment. Authentication and authorization are required before exposing the APIs publicly.

| Service | HTTP operations |
| --- | --- |
| Orders | `POST /api/orders` creates an order and requires the `Idempotency-Key` header. `GET /api/orders/{id}` returns its state. `POST /api/orders/{id}/cancellation` records a cancellation request. |
| Inventory | `PUT /api/inventory/stock/{productId}` registers stock and `GET` on the same path reads availability. `PUT` and `DELETE /api/inventory/reservations/{orderId}` reserve and release stock. |
| Payments | `PUT /api/payments/{orderId}` registers payment terms and `GET` on the same path reads the result. `PUT /api/payments/{orderId}/outcome` records an observed charge, decline, no-charge outcome, or refund. |

## Messaging

| Producer or consumer | Contract | Outcome |
| --- | --- | --- |
| Orders HTTP creation | Publishes `OrderCreatedV1` | A committed event describes the new order, amount, currency and lines. |
| `inventory-reserve-v1` | Receives `ReserveInventoryV1` | Publishes `InventoryReservationEvaluatedV1`. |
| `payments-register-v1` | Receives `RegisterPaymentV1` | Publishes `PaymentRegistrationEvaluatedV1`. A successful result records the payment terms in `Pending`. |

Send commands to the named queues. Bind subscriber queues to the events before publishing. Creating an order publishes its event, and the future Saga will decide when to send the commands. Each database owns its MassTransit Inbox and Outbox tables. The API `/health` checks the database and the bus. During a broker outage, a request that reaches Orders can still commit its data and outbox row. The local Aspire database and broker use disposable containers. See the [transactional messaging decision](../docs/adr/0006-transactional-messaging.md) for transaction boundaries and replay behavior.

## Integration tests

The integration projects start PostgreSQL 17.12 and RabbitMQ 4.4 through Testcontainers, migrate fresh databases, and exercise the APIs with WebApplicationFactory. The fixtures provide isolated connection strings and dispose of the containers. The messaging tests send and receive messages on the real broker and inspect the committed database state.

## Accepted design decisions

- Accept cancellation during order processing and keep it pending until the required release or refund is confirmed. Treat a confirmed order as terminal in the first version.
- Apply short, bounded retries for transient messaging failures. Evaluate durable redelivery using RabbitMQ quorum queues or a persistent scheduler, including restart tests for the selected approach. Keep saga deadlines explicit and persist their outcome.
- Resolve Aspire-managed service endpoints through an explicit Ocelot provider. Verify discovery with dynamic ports and demonstrate that two actual service replicas receive traffic.
