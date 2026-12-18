namespace DurableOutbox;

/// <summary>
/// What an operator needs to see and fix stuck messages. The library adds no endpoints: the service
/// decides who may call these.
/// </summary>
public interface IOutboxAdmin
{
    /// <summary>
    /// Returns one page of <see cref="OutboxMessageStatus.Parked"/> or <see cref="OutboxMessageStatus.Rejected"/>
    /// messages by its number, from 1, newest finished first and then by ID, optionally of one kind and of one record.
    /// <see cref="OutboxQuery.Limit"/> is the page size. The page also carries the count and the oldest creation time
    /// of every message the query matches, not only those on it. A page past the end has no entries and the true
    /// figures.
    /// </summary>
    /// <remarks>
    /// <para>
    /// For only the figures, such as a count of parked messages with the oldest, ask for page 1 with a limit of 1. To
    /// find one record's undelivered message, set <see cref="OutboxQuery.RecordRef"/> and read page 1 of
    /// <c>Parked</c>, then of <c>Rejected</c>.
    /// </para>
    /// <para>
    /// The page and its figures are two plain reads, and so are two pages. Outside a transaction they can see
    /// different moments, and a message that is parked, retried or cancelled between two pages moves every later
    /// entry, so one can be shown twice or not at all.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">The status is neither <c>Parked</c> nor <c>Rejected</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The limit is outside 1 to 1,000, or the page is less than 1.</exception>
    Task<OutboxPage> ListAsync(OutboxQuery query, int page, CancellationToken cancellationToken);

    /// <summary>
    /// Reads one message by its ID, in any status from <see cref="OutboxMessageStatus.Pending"/> to
    /// <see cref="OutboxMessageStatus.Cancelled"/>, filled as an entry of <see cref="ListAsync"/> is, with its
    /// most recent 20 errors. Returns null when no message has that ID.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is a plain read by primary key: it takes no lock, opens no transaction and changes nothing. Inside a
    /// transaction open on the same <c>DbContext</c>, it reads what that transaction sees.
    /// </para>
    /// <para>
    /// Use it to say why <see cref="RetryAsync"/> or <see cref="CancelAsync"/> returned false: no such message, or
    /// a message in a status the operation does not apply to. The read and the operation are separate statements,
    /// so the worker or another operator can change the message between them. The boolean those operations return
    /// is still the answer to whether they acted; this read only explains a false.
    /// </para>
    /// </remarks>
    Task<OutboxMessageInfo?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Makes a <c>Parked</c> or <c>Rejected</c> message due at once, with its attempts reset and its errors kept.
    /// Returns false when the message does not exist or is in another status.
    /// </summary>
    Task<bool> RetryAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Cancels a <c>Pending</c> or <c>Parked</c> message for good. An attempt running when it is cancelled
    /// has its outcome refused, and its handler is cancelled at the next lease renewal. Returns false when
    /// the message does not exist or is in another status.
    /// </summary>
    Task<bool> CancelAsync(Guid id, CancellationToken cancellationToken);
}
