using System.ComponentModel.DataAnnotations.Schema;

namespace DurableOutbox;

/// <summary>The row of the operator list's totals statement: every entry the list's filters match.</summary>
internal sealed class OutboxListTotals
{
    [Column("TotalCount")]
    public long TotalCount { get; init; }
    [Column("OldestCreatedAt")]
    public DateTimeOffset? OldestCreatedAt { get; init; }
}
