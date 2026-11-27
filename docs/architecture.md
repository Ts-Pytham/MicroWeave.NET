# Reference architecture

Aspire starts the gateway, application processes, and local dependencies. The gateway resolves addresses from Aspire references and routes HTTP to the owning service. Each service owns its PostgreSQL database and migrations. Inventory runs as two processes with one shared database and one set of queues.

```mermaid
flowchart LR
    Client --> Gateway["Ocelot gateway"]
    Gateway --> Orders
    Gateway --> InventoryA["Inventory"]
    Gateway --> InventoryB["Inventory replica"]
    Gateway --> Payments
    Orders -. availability read .-> InventoryA
    Orders --> OrdersDb[("Orders PostgreSQL")]
    InventoryA --> InventoryDb[("Inventory PostgreSQL")]
    InventoryB --> InventoryDb
    Payments --> PaymentsDb[("Payments PostgreSQL")]
    Orders <-->|"commands and events"| RabbitMQ
    InventoryA <--> RabbitMQ
    InventoryB <--> RabbitMQ
    Payments <--> RabbitMQ
```

## Service boundaries

API composes application use cases and their infrastructure adapters. Domain owns business invariants. Application works with ports and `Request` and `Response` contracts. Infrastructure implements persistence and external adapters. Services exchange versioned message contracts and HTTP responses.

```mermaid
flowchart TD
    Api --> Application
    Api --> Infrastructure
    Infrastructure --> Application
    Infrastructure --> Domain
    Application --> Domain
    Application --> Core["MicroWeave.Core"]
```

## Order progress and compensation

Orders runs a persisted Saga. The deadline worker resumes from PostgreSQL after a restart. The [order sample guide](../samples/README.md#order-saga) shows the normal message sequence and the simulator inputs.

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> PaymentPending: Inventory reserved
    Pending --> Rejected: Stock unavailable
    PaymentPending --> Confirmed: Charged by deadline
    PaymentPending --> RejectionPending: Payment declined
    RejectionPending --> Rejected: Inventory release confirmed
    Pending --> CancellationPending: Cancel or timeout
    PaymentPending --> CancellationPending: Cancel or timeout
    CancellationPending --> Cancelled: All required compensations confirmed
```

## Delivery and recovery

The API commits business state and a Bus Outbox row together. After a successful consume, the Consumer Outbox delivers the outgoing messages persisted with the consumer's local data and Inbox. The Inbox deduplicates the same transport ID for a bounded window. Business keys continue to guard operations when a sender issues a new message ID.

```mermaid
sequenceDiagram
    participant API as Orders API
    participant O as Orders database
    participant D as Outbox dispatcher
    participant R as RabbitMQ
    participant S as Orders Saga
    participant C as Inventory consumer
    participant I as Inventory database
    API->>O: Commit order and Bus Outbox
    D->>O: Read committed messages
    alt Broker is temporarily unavailable
        Note over O,D: Pending row survives process restart
        D->>O: Resume pending delivery after restart
    end
    D->>R: Publish OrderCreated
    R->>S: Deliver OrderCreated
    S->>O: Commit workflow update and outgoing command
    S->>R: Deliver committed reservation command
    R->>C: Deliver command at least once
    C->>I: Check Inbox and commit change with Consumer Outbox
    C->>R: Deliver committed result
```

See the [transactional messaging ADR](adr/0006-transactional-messaging.md), [Saga ADR](adr/0007-order-workflow.md), and [gateway ADR](adr/0008-gateway-and-http-resilience.md).
