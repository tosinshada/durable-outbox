# Proposal

## Why

The operator list pages by cursor: a caller passes the last entry of one page as `After` to get the next, and gets no total. Admin APIs that show the list to a person (Gti Switch's `GET /v1/admin/outbox-messages`, for the GTI portal, and the portal's own) page by number and show a total, and cannot build either from a cursor. Gti Switch also reads the whole parked and rejected lists with the cursor, only to find one record's message and to count parked messages with the oldest. Giving the list a total, the oldest creation time and a record filter lets every caller use one list by page number, so the cursor goes and the library is left with one way to list.

An earlier draft of this change (1.4.0, never published) added a page-number list beside the cursor. It is replaced by this one.

## What Changes

- **BREAKING** `IOutboxAdmin.ListAsync` becomes `Task<OutboxPage> ListAsync(OutboxQuery query, int page, CancellationToken cancellationToken)`. It returns one page by number from 1, with `Limit` (1 to 1,000) as the page size, in the same order as before: newest finished first, then by ID. A page past the end is empty, with the true totals.
- **BREAKING** `OutboxQuery.After` is removed, and with it paging by cursor. The old `ListAsync(OutboxQuery)` returning a list is removed.
- New public record `OutboxPage(Items, Page, PageSize, TotalCount, OldestCreatedAt)`. `TotalCount` is the number of messages the query's filters match; `OldestCreatedAt` is the earliest creation time among them, or null when none match.
- `OutboxQuery` gains `RecordRef`: when set, only messages whose record reference equals it are listed and counted.
- A page number below 1 throws `ArgumentOutOfRangeException`. The status and the limit are checked as before.
- Nothing about claiming, leases, retries, cancelling, giving up or `FindAsync` changes. The table, its indexes and its migrations are unchanged.
- The package version becomes 2.0.0, for both packages, because public members are removed. Version 1.4.0 is not released.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `operator-api`: parked and rejected messages are listed by page number, with the count and the oldest creation time of what the filters match, optionally of one record; listing after an entry is removed.

## Impact

- `src/DurableOutbox/Operator/IOutboxAdmin.cs`, `Operator/OutboxAdmin.cs`, `Operator/OutboxQuery.cs`, `Operator/OutboxPage.cs`, `Storage/OutboxSql.cs`.
- `Directory.Build.props` (version 2.0.0).
- `tests/DurableOutbox.Tests/Operations/OperatorTests.cs`, `Operations/NamingConventionTests.cs`.
- `docs/durable-outbox.md` (status header, 9.10, 9.14 decision 23, 9.15), `README.md` ("Fixing stuck messages", with how to move from 1.x).
- Services: Gti Switch and the GTI portal move to 2.0.0 and to the new `ListAsync`; Gti Switch's scans that read the whole list go. The transfer service stays on 1.2.0 and is not affected. These are changes in their own repositories, not in this one.
