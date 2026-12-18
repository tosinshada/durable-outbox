namespace DurableOutbox;

/// <summary>Which messages <see cref="IOutboxAdmin.ListAsync"/> lists and counts.</summary>
/// <param name="Status"><see cref="OutboxMessageStatus.Parked"/> or <see cref="OutboxMessageStatus.Rejected"/>.</param>
public sealed record OutboxQuery(OutboxMessageStatus Status)
{
    /// <summary>Only messages of this kind. Null lists every kind.</summary>
    public string? Kind { get; init; }

    /// <summary>Only messages whose record reference equals this. Null lists every record.</summary>
    public string? RecordRef { get; init; }

    /// <summary>The page size: the most entries a page holds, from 1 to 1,000. Default 50.</summary>
    public int Limit { get; init; } = 50;
}
