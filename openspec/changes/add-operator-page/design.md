# Design

## Context

The operator API (design 9.10) is `OutboxAdmin<TContext>`, scoped, on the service's `DbContext`. `ListAsync` runs `OutboxSql.List`, which writes the status into the text so the operator index's filter matches, orders by `finished_at DESC, id DESC`, and continues after an entry with a row comparison. See proposal.md for why a list by page number with a total is needed.

## Goals / Non-Goals

**Goals:**
- A page by number, in the list's order, with the count of what the same filters match.

**Non-Goals:**
- A consistent snapshot across pages or between the page and the count. Each is a plain read.
- Removing or changing `ListAsync` and its cursor.

## Decisions

1. **Reuse `OutboxQuery`.** The status, the kind and the limit mean the same for both lists, so the count is always of what the list shows. `Limit` is the page size. `After` is refused, because the two ways of paging do not combine. Alternative: a new query type — rejected, because it would repeat the filters and could drift.
2. **Two statements: the page with `LIMIT @limit OFFSET @offset`, then `count(*)`.** Both have the status in the text and the same kind filter, so the operator index serves them as it serves the list. A window function (`count(*) OVER ()`) would return no count for a page past the end, which must still show the true total.
3. **The order ends in the ID.** Entries finished in the same instant keep their places on every read, so pages do not repeat or skip them while nothing changes.
4. **The offset is computed in 64 bits** and passed as `bigint`, so no page number overflows it. A page past the end returns no rows.
5. **`TotalCount` is a `long`,** as `count(*)` returns.
6. **The checks shared with `ListAsync`** (null query, status, limit) move into one helper, so both lists refuse the same queries the same way.
7. **The new interface member is a minor change,** for the reason in decision 21. Recorded as decision 23 in 9.14.

## Risks / Trade-offs

- [A message parked, retried or cancelled between two page reads shifts later entries, so one can be shown twice or not at all, and the count can differ from the page] → Accepted for a screen a person reads. Documented on the method, in 9.10 and in the README; `ListAsync` with `After` remains the way to read every entry exactly once.
- [Large offsets read and skip rows] → The list holds only messages that need a person, so it stays small.
