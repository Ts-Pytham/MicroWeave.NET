# ADR 0007 · Persist the order Saga and its deadlines

## Context

Orders, Inventory and Payments commit independently. An order can be cancelled while a reservation or payment is in flight. A confirmation can arrive after its deadline or after a compensation request.

## Decision

Use a MassTransit consumer as the Orders process manager. The Order aggregate owns the business state and compensation flags. A related `order_workflows` row records the next deadline, timeout, and compensation dispatch count. The Orders consumer locks the aggregate row with PostgreSQL and commits its transition and outgoing commands through the Consumer Outbox. HTTP cancellation writes the order and the cancellation event through the Bus Outbox.

Orders reserves inventory, requests payment and confirms on success. Missing or insufficient stock rejects the order immediately. A declined payment enters `RejectionPending` until Inventory confirms release. Cancellation or timeout enters `CancellationPending` and waits for the applicable release and payment compensation results. A result that arrives past an active deadline triggers cancellation. Later results from obsolete steps cannot advance the order.

The deadline worker reads persisted due dates. It locks and rechecks each order before committing follow-up commands through the Bus Outbox. The default step deadline is 45 seconds. The worker dispatches missing compensations up to five times at 15-second intervals. An exhausted order remains pending and an error is logged. A later successful confirmation can still complete it.

Inventory retains a released reservation as a record of the completed operation. Payments serializes workflow commands per order. Compensation either refunds a charge or records cancellation without a charge. An early compensation closes the payment against a later charge. The simulator uses stable references derived from the order ID.

## Alternatives

A separate MassTransit state-machine repository could maintain its own workflow statuses. Keeping the business status on the aggregate avoids coordinating two copies of those transitions. An in-process timer would lose deadlines on restart. A broker scheduling plugin or quorum-based redelivery can support transport delivery policies. This workflow uses a PostgreSQL deadline worker for application-level recovery and regular durable RabbitMQ queues for transport.

## Consequences

The worker resumes deadlines from PostgreSQL after Orders restarts. Outbox, Inbox and business idempotency support repeated delivery. The payment provider is simulated. A real integration needs idempotency and reconciliation for provider calls that time out after the provider has accepted them. Historical orders with a previously delivered creation event are preserved without replaying it.
