# Reference system

The sample implements Orders, Inventory, and Payments as separate APIs with PostgreSQL persistence. Aspire starts Ocelot, the three services, and a local RabbitMQ broker. The Orders Saga reserves inventory, processes a simulated payment, and coordinates release and refund when required.

Each domain consumes `MicroWeave.Core` and each Infrastructure project consumes `MicroWeave.Messaging.MassTransit` from the repository's local NuGet feed. See the [build instructions](../README.md#build-and-test) to prepare the feed.

## Infrastructure layout

Each service keeps `DependencyInjection.cs` at the project root as its composition entry point. `Persistence/` contains the EF Core context, PostgreSQL store, persistence-only records, and versioned migrations. `Messaging/` contains MassTransit registration and consumers. `Workflows/` contains orchestration that coordinates service operations, and `Providers/` contains external provider adapters. A service only has the folders it needs. Existing namespaces and migration identities are preserved across the folder organization.

## Implemented domain rules

| Domain | Behavior |
| --- | --- |
| Orders | A new order starts `Pending`, has one line per product, and uses one currency for its total. Confirmation requires `InventoryReserved` and then `PaymentPending`. Unavailable stock causes immediate rejection. A declined payment leaves the order in `RejectionPending` until inventory is released. Cancellation waits for inventory release and, if payment was requested, confirmation of a refund or of no charge. |
| Inventory | Each order has one reservation. Reservation and release validate all lines before changing stock. While a reservation is held or rejected, repeating identical lines returns the recorded result. A different request for the same reservation conflicts. Release closes the reservation and prevents a late hold, including when release arrives before reserve. |
| Payments | Each order has one operation for a fixed amount and currency. The aggregate records one charge reference or decline reason, and one full refund after a charge. Repeated identical outcomes preserve the recorded state. `CancelWithoutCharge` records a confirmed no-charge outcome. A caller must resolve an uncertain provider outcome before calling it. |

The sample accepts positive monetary amounts with up to two fractional digits and currency codes of three uppercase ASCII letters. Inventory reservations and payments use the order ID as a business key. See [local transactions and concurrent writes](../docs/adr/0004-local-transactions.md) for the persistence guarantees.

## Run with Aspire

Start Docker and install the Aspire CLI 17 bundle. Prepare the local packages and restore the solution as described in the [build instructions](../README.md#build-and-test). From the repository root, run:

```sh
dotnet run --project samples/AppHost/MicroWeave.Samples.AppHost
```

Open the dashboard URL printed in the terminal. Send requests to the dynamic HTTP endpoint of the `gateway` resource. Aspire lists the gateway, three migration jobs, both Inventory instances, the other APIs, and RabbitMQ. The AppHost creates the three databases in one disposable PostgreSQL container. Each API instance starts after its corresponding migration job succeeds. The Gateway and APIs restore `MicroWeave.ServiceDefaults` from the same package that ships with the templates. It configures OTLP export for structured logs, runtime metrics, and HTTP and PostgreSQL telemetry. Inspect Structured Logs or Traces after sending a request.

Use `/alive` to check process liveness and `/health` to check readiness. The service health endpoints check PostgreSQL and RabbitMQ. The gateway checks destination configuration. The local dashboard launch profile uses loopback HTTP and keeps the dashboard sign-in token. See the [Aspire orchestration decision](../docs/adr/0005-aspire-orchestration.md).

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
| Orders | `POST /api/orders` creates an order and requires the `Idempotency-Key` header. `GET /api/orders/{id}` returns its state. `POST /api/orders/{id}/cancellation` records a cancellation request. `GET /api/orders/availability/{productId}` reads current availability from Inventory. |
| Inventory | `PUT /api/inventory/stock/{productId}` registers stock and `GET` on the same path reads availability. `PUT` and `DELETE /api/inventory/reservations/{orderId}` reserve and release stock. |
| Payments | `PUT /api/payments/{orderId}` registers payment terms and `GET` on the same path reads the result. `PUT /api/payments/{orderId}/outcome` records an observed charge, decline, no-charge outcome, or refund. |

## Gateway and HTTP resilience

Ocelot routes the listed HTTP operations to the addresses injected by Aspire. It uses Round Robin across `inventory` and `inventory-replica`. The gateway returns `X-Correlation-Id` and applies a per-IP request quota, timeout, and circuit breaker. The Orders availability query has its own bounded Polly retries for the internal read. See the [gateway decision](../docs/adr/0008-gateway-and-http-resilience.md).

For a standalone Gateway, supply `services__orders__http__0`, `services__inventory__http__0`, and `services__payments__http__0` with the respective base HTTP URLs. Set `services__inventory-replica__http__0` to add the second instance. Set the Inventory address in the standalone Orders process as well to enable the availability query. The gateway quota can be adjusted with `Gateway__RequestsPerWindow` and `Gateway__RateLimitWindow`.

## Messaging

| Producer or consumer | Contract | Outcome |
| --- | --- | --- |
| Orders HTTP creation | Publishes `OrderCreatedV1` | A committed event describes the new order, amount, currency and lines. |
| `inventory-reserve-v1` | Receives `ReserveInventoryV1` | Publishes `InventoryReservationEvaluatedV1`. |
| `payments-register-v1` | Receives `RegisterPaymentV1` | Publishes `PaymentRegistrationEvaluatedV1`. A successful result records the payment terms in `Pending`. |

The Orders Saga consumes the creation and cancellation events on `orders-workflow-v1`. It sends commands to `inventory-reserve-v1`, `inventory-release-v1`, `payments-process-v1`, and `payments-compensate-v1`. The `payments-register-v1` endpoint continues to record terms for direct callers. Each database owns its MassTransit Inbox and Outbox tables. The API `/health` checks the database and the bus. During a broker outage, a request that reaches Orders can still commit its data and outbox row. Local Aspire resources use disposable containers. See the [transactional messaging decision](../docs/adr/0006-transactional-messaging.md).

## Order Saga

Register stock with the Inventory API, then post an order to Orders and poll its status. The simulator approves ordinary totals, declines `13.00`, and fails once before approving `17.00`. Totals `19.00` and `23.00` delay the simulated charge by 3 and 12 seconds, respectively. These are sample controls for exercising cancellation and deadlines.

```mermaid
sequenceDiagram
    participant O as Orders
    participant I as Inventory
    participant P as Payments
    O->>I: Reserve inventory
    I-->>O: Reservation result
    alt Inventory unavailable
        Note over O: Reject order
    else Inventory reserved
        O->>P: Process payment
        P-->>O: Payment result
        alt Charged within deadline
            Note over O: Confirm order
        else Declined
            O->>I: Release inventory
            I-->>O: Release confirmed
            Note over O: Reject order
        end
    end
```

On cancellation or deadline expiry, Orders requests release and compensates any payment it initiated. It stays in `CancellationPending` until those services confirm the outstanding actions. Configure deadlines with `OrderWorkflow__StepTimeout` and `OrderWorkflow__CompensationInterval`. See the [workflow persistence and recovery decision](../docs/adr/0007-order-workflow.md).

## Integration tests

The integration projects start PostgreSQL 17.12 and RabbitMQ 4.4 through Testcontainers, migrate fresh databases, and exercise the APIs with WebApplicationFactory. The fixtures provide isolated connection strings and dispose of the containers. The messaging tests send and receive messages on the real broker and inspect the committed database state.

The Aspire integration test drives the Saga through Ocelot and covers retries, idempotency, cancellation, and recovery after restarts. The [runtime image smoke test](../docs/operations.md#runtime-images) validates the Linux images against fresh infrastructure.

## Accepted design decisions

- Accept cancellation during order processing and keep it pending until the required release or refund is confirmed. Treat a confirmed order as terminal in the first version.
- Apply short, bounded retries for transient messaging failures. Evaluate durable redelivery using RabbitMQ quorum queues or a persistent scheduler, including restart tests for the selected approach. Keep saga deadlines explicit and persist their outcome.
