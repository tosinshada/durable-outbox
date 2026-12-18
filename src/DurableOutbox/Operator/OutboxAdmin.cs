using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace DurableOutbox;

internal sealed class OutboxAdmin<TContext>(TContext context, OutboxSqlProvider<TContext> sql, TimeProvider time) : IOutboxAdmin
    where TContext : DbContext
{
    private const int MaxLimit = 1_000;

    public async Task<IReadOnlyList<OutboxMessageInfo>> ListAsync(OutboxQuery query, CancellationToken cancellationToken)
    {
        var status = ListedStatus(query);

        if (query.After is { FinishedAt: null })
        {
            throw new ArgumentException("The entry to continue after has no finish time.", nameof(query));
        }

        List<NpgsqlParameter> parameters = [Limit(query), .. Kind(query)];
        if (query.After is { } after)
        {
            parameters.Add(new NpgsqlParameter("after_finished_at", NpgsqlDbType.TimestampTz) { Value = after.FinishedAt!.Value });
            parameters.Add(new NpgsqlParameter("after_id", NpgsqlDbType.Uuid) { Value = after.Id });
        }

        var rows = await context.Database
            .SqlQueryRaw<OutboxListRow>(
                sql.Get(context).List(status, byKind: query.Kind is not null, afterEntry: query.After is not null),
                [.. parameters])
            .ToListAsync(cancellationToken);

        return [.. rows.Select(ToInfo)];
    }

    public async Task<OutboxPage> ListPageAsync(OutboxQuery query, int page, CancellationToken cancellationToken)
    {
        var status = ListedStatus(query);

        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(page), page, "The page number must be 1 or more.");
        }

        if (query.After is not null)
        {
            throw new ArgumentException("A page by number cannot also continue after an entry.", nameof(query));
        }

        var statements = sql.Get(context);
        var byKind = query.Kind is not null;

        // The offset is worked out in 64 bits: an int page times a limit of at most 1,000 cannot overflow it, and a
        // page past the end returns no entries with the true count.
        var offset = (page - 1L) * query.Limit;
        var rows = await context.Database
            .SqlQueryRaw<OutboxListRow>(
                statements.Page(status, byKind),
                [Limit(query), new NpgsqlParameter("offset", NpgsqlDbType.Bigint) { Value = offset }, .. Kind(query)])
            .ToListAsync(cancellationToken);

        var counts = await context.Database
            .SqlQueryRaw<long>(statements.Count(status, byKind), [.. Kind(query)])
            .ToListAsync(cancellationToken);

        return new OutboxPage([.. rows.Select(ToInfo)], page, query.Limit, counts.Single());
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

    /// <summary>The list's status as the SQL writes it, after the checks every list applies to its query.</summary>
    private static string ListedStatus(OutboxQuery query)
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

        return status;
    }

    private static NpgsqlParameter Limit(OutboxQuery query) => new("limit", NpgsqlDbType.Integer) { Value = query.Limit };

    private static IEnumerable<NpgsqlParameter> Kind(OutboxQuery query) =>
        query.Kind is null ? [] : [new NpgsqlParameter("kind", NpgsqlDbType.Text) { Value = query.Kind }];

    private static NpgsqlParameter Id(Guid id) => new("id", NpgsqlDbType.Uuid) { Value = id };

    private NpgsqlParameter Now() => new("now", NpgsqlDbType.TimestampTz) { Value = time.GetUtcNow() };
}
