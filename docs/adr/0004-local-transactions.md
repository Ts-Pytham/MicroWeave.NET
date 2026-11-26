# ADR 0004 · Local transactions and concurrent writes

## Context

Orders, Inventory, and Payments have separate PostgreSQL databases. Requests can retry or overlap, including operations on multiple inventory products. Each service needs to commit a durable outcome in its own database.

## Decision

- Orders writes the aggregate, its lines, and the idempotency record in one EF Core save. The idempotency table has a unique request key. A request fingerprint uses canonical line order and monetary precision so equivalent requests return the original ID. Reusing the key for different input returns `409`. The idempotency key is scoped to the sample's order creation endpoint. Add tenant scoping when an application introduces tenant identity.
- Inventory opens one transaction per reservation or release. A transaction-scoped PostgreSQL advisory lock serializes requests for the same order even before its reservation exists. It locks stock rows in product order before evaluating the aggregate. Each EF Core `ExecuteUpdateAsync` statement filters for sufficient available stock when reserving or sufficient reserved stock when releasing. If it does not affect exactly one row, the operation rolls back. A database check constraint also enforces that reserved quantity stays between zero and on-hand stock. Each stock update and the reservation outcome share the transaction. A rejection or release-before-reserve is durable, so a late request cannot silently reopen the reservation.
- Orders and Payments use the PostgreSQL `xmin` system column for optimistic concurrency. A stale tracked update returns a conflict. Payments has a unique row per order and returns the recorded result for equivalent operation terms.

## Alternatives

Optimistic stock updates alone require retrying or recomputing a multi-line reservation when any stock row changes. PostgreSQL serializable isolation would also require retrying serialization failures. The selected transaction uses locks for predictable reservation decisions and keeps conditional updates at the write boundary.

## Consequences

Schema changes are applied per service through versioned migrations before starting replicas. The design relies on PostgreSQL behavior and integration tests run on PostgreSQL. Later messaging can place outbound records in the corresponding local transactions.

## Trade-offs

Concurrent operations on popular products can wait for row locks. Stable lock ordering reduces deadlocks between multi-product reservations. Keep the transaction short and perform network work outside it.
