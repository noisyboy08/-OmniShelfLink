# ADR-001: SERIALIZABLE Transaction Isolation for Inventory Claims

**Date:** 2024-01-15
**Status:** Accepted

## Context
50+ Kirana stores may simultaneously attempt to claim inventory of a popular
product (e.g. Surf Excel 1kg during peak season). Without proper isolation,
two concurrent reads could both see 5 units available and both proceed,
resulting in -5 units — a corrupted inventory state.

## Decision
Use SERIALIZABLE isolation level with UPDLOCK + ROWLOCK hints on the
WarehouseInventory row in the ClaimInventoryStock stored procedure.

## Consequences
- **Positive:** Zero possibility of negative inventory. Concurrent claims are
  serialized at the row level — not the table level — preserving throughput.
- **Positive:** ROWLOCK prevents table-level escalation that SERIALIZABLE alone
  could cause under high concurrency.
- **Trade-off:** Slight latency increase per claim request (~2-5ms). Acceptable
  for this domain where correctness outweighs raw speed.

## Alternatives Rejected
- READ COMMITTED: Allows phantom reads — two transactions see same available
  stock before either commits. Rejected.
- Optimistic concurrency only (EF rowversion): Causes excessive retry storms
  under peak load. Rejected as primary mechanism.
