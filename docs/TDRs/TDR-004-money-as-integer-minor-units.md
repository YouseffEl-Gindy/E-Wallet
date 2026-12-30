# TDR-004: Money Stored as Integer Minor Units

- **Status:** Accepted
- **Date:** 2026-12-18
- **Related:** [PRD-001](../PRDs/PRD-001-e-wallet-overview.md) (BR-01, BR-02)

## Context

Floating-point numbers (`float`, `double`) cannot represent most decimal fractions exactly (e.g. 0.1 + 0.2 ≠ 0.3).
In a wallet, these small errors add up and create money that does not exist, or lose money that does.

## Decision

| Detail | Decision | Tag |
|---|---|---|
| Representation | Money is a **whole number of minor units** (piasters for EGP; 1 EGP = 100 piasters). 100.05 EGP → **10005**. | Agreed |
| Display | Shown in major units: pounds = amount ÷ 100, piasters = remainder (always 2 digits). 10005 → "100.05". | Agreed |
| C# type | `long` (64-bit integer). | Agreed |
| SQL Server type | `BIGINT`. | Agreed |
| API | Amounts go in and out of the API as **integers in minor units** (e.g. `"amountMinor": 10005`). The client converts for display. No decimal or floating point anywhere, not even in JSON. | Agreed |
| In code | One small `Money` value type in `Shared` wraps the `long` and does the formatting, so the conversion rule lives in one place. | Agreed |
| Currency | **EGP only**. No currency field is stored. | Agreed |
| Limits | Minimum 1 EGP = `100`, maximum 50,000 EGP = `5000000` per operation (PRD-001 BR-11). | Agreed |

## Consequences

- All arithmetic is exact integer arithmetic.
- `long` holds up to about 9.2 × 10¹⁸ minor units, far beyond any wallet balance. JSON integers are exact up to
  2⁵³ (about 9 × 10¹⁵ piasters = 90 trillion EGP) for JavaScript clients, which is also enough.

## Alternatives considered

| Option | Why not |
|---|---|
| `float` / `double` | Inexact. This is the problem we are avoiding. |
| `decimal` (C#) / `DECIMAL(19,4)` (SQL) | Exact, but allows fractions of a piaster, and needs more care in JSON/JavaScript. The owner chose integer minor units. |
