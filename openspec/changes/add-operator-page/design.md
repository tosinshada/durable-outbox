# Design

## Context

The operator API (design 9.10) is `OutboxAdmin<TContext>`, scoped, on the service's `DbContext`. In 1.3.0, `ListAsync` runs `OutboxSql.List`, which writes the status into the SQL text so the planner can match the operator index's filter, `(kind, finished_at) WHERE status IN ('Parked', 'Rejected')`, orders by `finished_at DESC, id DESC`, and continues after an entry with a row comparison. Rows are read into `OutboxListRow`, whose properties name their result columns with `[Column]` so an EF Core naming convention does not rename them (decision 19), and mapped by `ToInfo`.

The unreleased 1.4.0 draft on `dev` added `ListPageAsync` beside it, with `Page` and `Count` statements in `OutboxSql` and the query checks shared in one helper. This design keeps that work and removes the cursor. See proposal.md for why.

The callers today: Gti Switch's admin endpoint and the GTI portal page by number. Gti Switch's `OutboxOperator` also reads the whole list by cursor to find the parked or rejected message of one record (`FindUndeliveredAsync`) and to count parked messages with the oldest creation time (`CountParkedAsync`). The transfer service does not use the operator list.

## Goals / Non-Goals

**Goals:**
- One list method, by page number, that also answers what Gti Switch's scans read the whole list for.
- No change to the table or its indexes, so no service has to migrate.

**Non-Goals:**
- A consistent snapshot across pages, or between a page and its totals. Each statement is a plain read.
- Listing statuses other than `Parked` and `Rejected`, or filtering by anything but kind and record.

## Decisions

1. **The page method takes the name `ListAsync`.** With the cursor list gone, the page list is the only list, and 2.0.0 is a breaking release anyway. `ListPageAsync` was never published. Alternative: keep `ListPageAsync` — rejected, because it names a distinction that no longer exists.
2. **The page number stays a parameter, and `Limit` keeps its name.** `ListAsync(query, page, ct)` is the shape Gti Switch and the portal already call, so they change only the method name. Alternatives: a `Page` property on `OutboxQuery`, or renaming `Limit` to `PageSize` — both rejected as churn for every caller with no gain in behaviour.
3. **The record lookup is a filter, `OutboxQuery.RecordRef`, not a new method.** It is an exact match on `record_ref`, added as `AND record_ref = @record_ref`, and applies to the page and its totals alike. A caller looking for one record's undelivered message lists page 1 of `Parked`, then of `Rejected`, with that record and a small limit. Alternative: `FindByRecordAsync(kind, recordRef)` — rejected, because it would need its own rule for which status and which of several messages wins, where the filter reuses the list's order and gives the count.
4. **The oldest creation time is returned on the page, beside the count, not by a separate count method.** The totals statement becomes `SELECT count(*), min(created_at)` under the same filters, so both figures always describe what the list shows. A caller that only wants the figures asks for page 1 with a limit of 1. Alternative: a `CountAsync` returning the count and the oldest — rejected, because it is a second method with the same filters, and the page already needs the count.
5. **Two statements per page: the entries with `LIMIT @limit OFFSET @offset`, then the totals.** Both have the status in the text and the same kind and record filters. A window function (`count(*) OVER ()`) returns no totals for a page past the end, which must still show them. One statement joining the totals to the page would give one snapshot, but its rows would mix two shapes; the separate statements reuse `OutboxListRow` and `ToInfo` unchanged.
6. **The totals are read into a new internal row type** whose properties name their result columns with `[Column]`, for the reason in decision 19. `TotalCount` is a `long`, as `count(*)` returns; `OldestCreatedAt` is null when nothing matches.
7. **The offset is computed in 64 bits** and passed as `bigint`, so no page number overflows it.
8. **No new index.** With a kind, the operator index finds that kind's parked or rejected entries in order; the record filter and `min(created_at)` are checked on those rows. Without a kind, every parked or rejected entry is read, as the list already does. That set holds only messages that need a person, so it stays small. None of these statements is on the claim path.
9. **Major version, 2.0.0, for both packages.** Removing `OutboxQuery.After` and changing `ListAsync`'s signature removes public members (`docs/releasing.md`). Recorded as decision 23 in 9.14, replacing the unreleased 1.4.0 decision.

## Risks / Trade-offs

- [A message parked, retried or cancelled between two page reads shifts later entries, so one can be shown twice or not at all, and a page's totals can differ from its entries] → Accepted for screens a person reads. Documented on the method, in 9.10 and in the README. No caller is left that must read every entry exactly once: the record filter and the totals replace Gti Switch's full reads.
- [A service on 1.x that pages with `After` stops compiling on 2.0.0] → It is a major version, and the README says how to move: page by number, or use `RecordRef` and the totals instead of reading everything. 1.x stays on nuget.org.
- [Large offsets read and skip rows; the totals read every matching row] → Bounded by the size of the parked and rejected set, which is small by design.

## Migration Plan

1. Build and pack 2.0.0 locally; Gti Switch and the portal move to it in their own repositories and run their tests against the local package.
2. Publish 2.0.0 with the owner's approval (`docs/releasing.md`).
3. Rollback: a service pins 1.x again and restores its old calls; the table is unchanged, so no data step is needed.
