# Tasks

## 1. Design document

- [x] 1.1 Update `docs/durable-outbox.md` first: the API, statements and text of 9.10 for one list by page number with `RecordRef`, `TotalCount` and `OldestCreatedAt`; decision 23 in 9.14 rewritten for 2.0.0; the status header for 2.0.0 in place of 1.4.0. Verify 9.10 and 9.14 mention `After` and 1.4.0 only where they record the removal, and `ListPageAsync` nowhere.

## 2. Library

- [x] 2.1 In `OutboxSql`, remove the cursor condition and the old `List` statement, make `Page` and `Count` take the record filter, and make `Count` also return `min(created_at)`; verify `dotnet build` passes.
- [x] 2.2 Add `RecordRef` to `OutboxQuery` and remove `After`; add `OldestCreatedAt` to `OutboxPage`; add the internal totals row type with `[Column]` names; verify `dotnet build` passes with no warnings.
- [x] 2.3 In `IOutboxAdmin` and `OutboxAdmin`, remove the cursor `ListAsync` and rename `ListPageAsync` to `ListAsync`, with XML docs covering the totals, the record filter and that pages are separate reads; verify `dotnet build` passes with no warnings and `grep` finds no `After` or `ListPageAsync` in `src/`.

## 3. Tests

- [x] 3.1 In `OperatorTests`, remove the cursor paging test and move every list call to the new `ListAsync`; extend the paging test to check `OldestCreatedAt` on every page, including the page past the end; verify it passes.
- [x] 3.2 Add to `OperatorTests`: a record filter returns only that record's messages, with the count of them, beside another record's message of the same kind; listing a status with no messages gives no entries, a count of 0 and no oldest time. Verify both pass.
- [x] 3.3 Move `NamingConventionTests` to the new `ListAsync`, so the totals row's columns are also read under a naming convention; verify it passes.

## 4. Release

- [x] 4.1 Update the README's "Fixing stuck messages" section for one list by page number, with a short note on moving from 1.x (paging with `After`, reading everything to find one record or to count); verify no mention of `After` or `ListPageAsync` is left.
- [x] 4.2 Set `VersionPrefix` to 2.0.0, delete the 1.4.0 packages from `artifacts/`, and verify `dotnet pack` produces both 2.0.0 packages, the kit's depending on `DurableOutbox` `[2.0.0]`.
- [x] 4.3 Record what was verified in 9.15, replacing the 1.4.0 entry.

## 5. Whole change

- [x] 5.1 Run `dotnet build` and `dotnet test` with Docker running, and report the results as they are.
