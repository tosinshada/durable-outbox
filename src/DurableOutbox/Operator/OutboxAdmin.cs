using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace DurableOutbox;

internal sealed class OutboxAdmin<TContext>(TContext context, OutboxSqlProvider<TContext> sql, TimeProvider time) : IOutboxAdmin
    where TContext : DbContext
{
    private const int MaxLimit = 1_000;

    public async Task<OutboxPage> ListAsync(OutboxQuery query, int page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var status = query.Status switch
        {
            OutboxMessageStatus.Parked => OutboxStatus.Parked,
            OutboxMessageStatus.Rejected => OutboxStatus.Rejected,
            _ => throw new ArgumentException(
                $"Only Parked and Rejected messages can be listed, not {query.Status}.", nameof(query)),
        };

        if (query.Limit is < 1 or > MaxLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(query), query.Limit, $"The limit must be from 1 to {MaxLimit}.");
        }

        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(page), page, "The page number must be 1 or more.");
        }

        var statements = sql.Get(context);
        var (byKind, byRecord) = (query.Kind is not null, query.RecordRef is not null);

        // The offset is worked out in 64 bits: an int page times a limit of at most 1,000 cannot overflow it, and a
        // page past the end returns no entries with the true totals.
        var offset = (page - 1L) * query.Limit;
        var rows = await context.Database
            .SqlQueryRaw<OutboxListRow>(
                statements.List(status, byKind, byRecord),
                [
                    new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = query.Limit },
                    new NpgsqlParameter("offset", NpgsqlDbType.Bigint) { Value = offset },
                    .. Filters(query),
                ])
            .ToListAsync(cancellationToken);

        // An aggregate without GROUP BY returns one row, also when nothing matches.
        var totals = (await context.Database
            .SqlQueryRaw<OutboxListTotals>(statements.Totals(status, byKind, byRecord), [.. Filters(query)])
            .ToListAsync(cancellationToken)).Single();

        return new OutboxPage([.. rows.Select(ToInfo)], page, query.Limit, totals.TotalCount, totals.OldestCreatedAt);
    }

    public async Task<OutboxMessageInfo?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        // Read as a list rather than with FirstOrDefaultAsync, which would wrap the statement in a subquery.
        // The primary key returns at most one row.
        var rows = await context.Database
            .SqlQueryRaw<OutboxListRow>(sql.Get(context).Find, Id(id))
            .ToListAsync(cancellationToken);

        return rows is [var row] ? ToInfo(row) : null;
    }

    public async Task<bool> RetryAsync(Guid id, CancellationToken cancellationToken) =>
        await context.Database.ExecuteSqlRawAsync(sql.Get(context).Retry, [Id(id), Now()], cancellationToken) == 1;

    public async Task<bool> CancelAsync(Guid id, CancellationToken cancellationToken) =>
        await context.Database.ExecuteSqlRawAsync(sql.Get(context).Cancel, [Id(id), Now()], cancellationToken) == 1;

    private static OutboxMessageInfo ToInfo(OutboxListRow row) => new(
        row.Id,
        row.Kind,
        row.RecordRef,
        row.UniqueKey,
        row.Priority,
        Enum.Parse<OutboxMessageStatus>(row.Status),
        row.Attempts,
        row.CreatedAt,
        row.Deadline,
        row.FinishedAt,
        row.LastError,
        Errors(row.Errors));

    private static OutboxAttemptError[] Errors(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.EnumerateArray().Select(entry => new OutboxAttemptError(
            entry.GetProperty("attempt").GetInt32(),
            entry.GetProperty("at").GetDateTimeOffset(),
            entry.GetProperty("error").GetString()!))];
    }

    /// <summary>The parameters of the list's optional filters, for the page and its totals alike.</summary>
    private static IEnumerable<NpgsqlParameter> Filters(OutboxQuery query)
    {
        if (query.Kind is not null)
        {
            yield return new NpgsqlParameter("kind", NpgsqlDbType.Text) { Value = query.Kind };
        }

        if (query.RecordRef is not null)
        {
            yield return new NpgsqlParameter("record_ref", NpgsqlDbType.Text) { Value = query.RecordRef };
        }
    }

    private static NpgsqlParameter Id(Guid id) => new("id", NpgsqlDbType.Uuid) { Value = id };

    private NpgsqlParameter Now() => new("now", NpgsqlDbType.TimestampTz) { Value = time.GetUtcNow() };
}
