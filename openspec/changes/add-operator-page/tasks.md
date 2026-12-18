# Tasks

## 1. Design document

- [x] 1.1 Update `docs/durable-outbox.md` first: `ListPageAsync` and `OutboxPage` in 9.10 with their statements, decision 23 in 9.14, and the status header for 1.4.0.

## 2. Library

- [x] 2.1 Add `Page` and `Count` to `OutboxSql`, with the list's filters and order, and verify `dotnet build` passes.
- [x] 2.2 Add `OutboxPage`, add `ListPageAsync` to `IOutboxAdmin` with XML docs (including that pages are separate reads), and implement it in `OutboxAdmin`, sharing the query checks with `ListAsync`; verify `dotnet build` passes with no warnings.

## 3. Tests

- [x] 3.1 Add to `OperatorTests`: pages by number hold each entry once, in the list's order, with ties on the finish time broken by ID, each with the count the status and kind match; a page past the end is empty with the count; without a kind the count covers every kind; page 0 and an `After` are refused. Verify it passes.

## 4. Release

- [x] 4.1 Update the README's "Fixing stuck messages" section.
- [x] 4.2 Set `VersionPrefix` to 1.4.0 and verify `dotnet pack` produces both packages.
- [x] 4.3 Record what was verified in 9.15.

## 5. Whole change

- [x] 5.1 Run `dotnet build` and `dotnet test` with Docker running, and report the results as they are.
