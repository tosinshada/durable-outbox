# Proposal

## Why

`IOutboxAdmin.ListAsync` lists parked or rejected messages by cursor: the caller passes the last entry of one page as `After` to get the next, and there is no total. A service whose own admin API pages by number and shows a total, such as Gti Switch's `GET /v1/admin/outbox-messages` for the GTI portal, cannot build either from the cursor list without reading every entry. A service must not read the outbox table itself.

## What Changes

- `IOutboxAdmin` gains `Task<OutboxPage> ListPageAsync(OutboxQuery query, int page, CancellationToken cancellationToken)`. It takes the same query, with `Limit` (1 to 1,000) as the page size and a page number from 1, and returns that page's entries in the list's order (newest finished first, then by ID) with `TotalCount`, the number of messages the same status and kind match. A page past the end is empty with the true count.
- A new public record, `OutboxPage(Items, Page, PageSize, TotalCount)`.
- A page number below 1 throws `ArgumentOutOfRangeException`; an `After` throws `ArgumentException`.
- `ListAsync` and its cursor are unchanged, so services on earlier versions, and callers that must read every entry exactly once, keep working.
- Nothing about claiming, leases, retries or giving up changes. The table and its migrations are unchanged.
- The package version becomes 1.4.0. The member is new on an interface only the library implements, so the release is minor (decision 21).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `operator-api`: an operator can list parked or rejected messages by page number, with a total.

## Impact

- `src/DurableOutbox/Operator/IOutboxAdmin.cs`, `Operator/OutboxAdmin.cs`, `Operator/OutboxQuery.cs`, `Operator/OutboxPage.cs` (new), `Storage/OutboxSql.cs`.
- `Directory.Build.props` (version 1.4.0).
- `tests/DurableOutbox.Tests/Operations/OperatorTests.cs`.
- `docs/durable-outbox.md` (status header, 9.10, 9.14 decision 23, 9.15), `README.md` ("Fixing stuck messages").
