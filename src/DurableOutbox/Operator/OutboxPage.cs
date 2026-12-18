namespace DurableOutbox;

/// <summary>One page of the operator list, as <see cref="IOutboxAdmin.ListAsync"/> returns it.</summary>
/// <param name="Items">The entries on this page, newest finished first. Empty for a page past the end.</param>
/// <param name="Page">The page number asked for, from 1.</param>
/// <param name="PageSize">The most entries a page holds: the query's <see cref="OutboxQuery.Limit"/>.</param>
/// <param name="TotalCount">Every message the query's status, kind and record match, not only those on this page.</param>
/// <param name="OldestCreatedAt">
/// The earliest creation time among every message the query matches, not only those on this page. Null when none
/// matches.
/// </param>
public sealed record OutboxPage(
    IReadOnlyList<OutboxMessageInfo> Items, int Page, int PageSize, long TotalCount, DateTimeOffset? OldestCreatedAt);
