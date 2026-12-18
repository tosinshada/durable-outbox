using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DurableOutbox.Tests;

public sealed class OperatorTests(PostgresFixture postgres) : OutboxTestBase(postgres)
{
    [Fact]
    public async Task Parked_and_rejected_messages_are_listed_by_kind_newest_first()
    {
        await AddAsync(new OutboxMessage(Kind, "parked-first"), new OutboxMessage(OtherKind, "other-parked"));
        await ParkAllDueAsync(Kind);
        await ParkAllDueAsync(OtherKind);
        Time.Advance(TimeSpan.FromSeconds(1));
        await AddAsync(new OutboxMessage(Kind, "parked-second"));
        await ParkAllDueAsync(Kind);

        await AddAsync(new OutboxMessage(Kind, "completed"));
        var (completed, completedToken) = await ClaimOneAsync();
        Assert.True(await CompleteAsync(completed.Id, completedToken));

        await AddAsync(new OutboxMessage(Kind, "rejected"));
        var (rejected, rejectedToken) = await ClaimOneAsync();
        Assert.True(await RejectAsync(rejected.Id, rejectedToken, "unknown customer"));

        var parked = await ListAsync(new OutboxQuery(OutboxMessageStatus.Parked) { Kind = Kind });
        Assert.Equal(2, parked.TotalCount);
        Assert.Equal(["parked-second", "parked-first"], parked.Items.Select(message => message.RecordRef));
        Assert.All(parked.Items, message =>
        {
            Assert.Equal(OutboxMessageStatus.Parked, message.Status);
            Assert.Equal("down", message.LastError);
            Assert.Equal((1, "down"), (Assert.Single(message.Errors).Attempt, message.Errors[0].Error));
        });

        var rejectedList = await ListAsync(new OutboxQuery(OutboxMessageStatus.Rejected));
        Assert.Equal("rejected", Assert.Single(rejectedList.Items).RecordRef);

        await Assert.ThrowsAsync<ArgumentException>(() => ListAsync(new OutboxQuery(OutboxMessageStatus.Pending)));
    }

    [Fact]
    public async Task Pages_by_number_hold_each_entry_once_in_order_with_the_figures_of_everything_the_filters_match()
    {
        var everyKindOldest = Time.GetUtcNow();
        await AddAsync(new OutboxMessage(OtherKind, "other"));
        await ParkAllDueAsync(OtherKind);
        Time.Advance(TimeSpan.FromSeconds(1));

        var kindOldest = Time.GetUtcNow();
        await AddAsync(new OutboxMessage(Kind, "older-1"), new OutboxMessage(Kind, "older-2"));
        await ParkAllDueAsync(Kind);
        Time.Advance(TimeSpan.FromSeconds(1));

        // Three finished in the same instant: the ID breaks the tie, on every read.
        await AddAsync(new OutboxMessage(Kind, "same-1"), new OutboxMessage(Kind, "same-2"), new OutboxMessage(Kind, "same-3"));
        await ParkAllDueAsync(Kind);

        var query = new OutboxQuery(OutboxMessageStatus.Parked) { Kind = Kind, Limit = 2 };
        var pages = new List<OutboxPage>();
        for (var number = 1; number <= 4; number++)
        {
            pages.Add(await ListAsync(query, number));
        }

        // The figures are of all five, on every page: page 1 holds none of the oldest, and page 4 holds nothing.
        Assert.Equal([2, 2, 1, 0], pages.Select(page => page.Items.Count));
        Assert.Equal([1, 2, 3, 4], pages.Select(page => page.Page));
        Assert.All(pages, page => Assert.Equal((2, 5L, (DateTimeOffset?)kindOldest), (page.PageSize, page.TotalCount, page.OldestCreatedAt)));

        var paged = pages.SelectMany(page => page.Items).ToList();
        Assert.Equal(5, paged.Select(message => message.Id).Distinct().Count());
        Assert.Equal(["same-1", "same-2", "same-3"], paged.Take(3).Select(message => message.RecordRef).Order());
        Assert.Equal(["older-1", "older-2"], paged.Skip(3).Select(message => message.RecordRef).Order());
        Assert.Equal(
            (await ListAsync(query with { Limit = 1_000 })).Items.Select(message => message.Id),
            paged.Select(message => message.Id));
        Assert.Equal(pages[0].Items.Select(message => message.Id), (await ListAsync(query)).Items.Select(message => message.Id));

        var everyKind = await ListAsync(query with { Kind = null });
        Assert.Equal((6L, (DateTimeOffset?)everyKindOldest), (everyKind.TotalCount, everyKind.OldestCreatedAt));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => ListAsync(query, page: 0));
    }

    [Fact]
    public async Task A_record_filter_lists_and_counts_only_that_records_messages()
    {
        await AddAsync(new OutboxMessage(Kind, "order-1"), new OutboxMessage(Kind, "order-1"), new OutboxMessage(Kind, "order-2"));
        await ParkAllDueAsync(Kind);

        var query = new OutboxQuery(OutboxMessageStatus.Parked) { Kind = Kind, RecordRef = "order-1" };
        var page = await ListAsync(query);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(["order-1", "order-1"], page.Items.Select(message => message.RecordRef));

        // Nothing matches: no entries, a count of 0 and no oldest time.
        var none = await ListAsync(query with { Status = OutboxMessageStatus.Rejected });
        Assert.Equal((0, 0L, (DateTimeOffset?)null), (none.Items.Count, none.TotalCount, none.OldestCreatedAt));
    }

    [Fact]
    public async Task Retry_and_cancel_apply_only_to_the_statuses_they_are_for()
    {
        await AddAsync(new OutboxMessage(Kind, "waiting"));
        var waiting = await RowAsync("waiting");

        Assert.False(await AdminAsync(admin => admin.RetryAsync(waiting.Id, Ct)));
        Assert.Equivalent(waiting, await RowAsync("waiting"));

        Assert.True(await AdminAsync(admin => admin.CancelAsync(waiting.Id, Ct)));
        var cancelled = await RowAsync("waiting");
        Assert.Equal(OutboxStatus.Cancelled, cancelled.Status);
        Assert.Equal(Time.GetUtcNow(), cancelled.FinishedAt);
        Assert.Empty((await ClaimAsync()).Messages);

        await AddAsync(new OutboxMessage(Kind, "completed"));
        var (completed, token) = await ClaimOneAsync();
        Assert.True(await CompleteAsync(completed.Id, token));

        Assert.False(await AdminAsync(admin => admin.CancelAsync(completed.Id, Ct)));
        Assert.Equal(OutboxStatus.Completed, (await RowAsync("completed")).Status);
    }

    [Fact]
    public async Task A_message_is_found_by_its_id_in_every_status_and_an_unknown_id_finds_nothing()
    {
        await AddAsync(new OutboxMessage(Kind, "completed"));
        var (completed, completedToken) = await ClaimOneAsync();
        Assert.True(await CompleteAsync(completed.Id, completedToken));

        await AddAsync(new OutboxMessage(Kind, "rejected"));
        var (rejected, rejectedToken) = await ClaimOneAsync();
        Assert.True(await RejectAsync(rejected.Id, rejectedToken, "unknown customer"));

        await AddAsync(new OutboxMessage(Kind, "parked"));
        await ParkAllDueAsync(Kind);

        await AddAsync(new OutboxMessage(Kind, "expired") { Deadline = Time.GetUtcNow() + TimeSpan.FromMinutes(1) });
        Time.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(OutboxStatus.Expired, Assert.Single((await ClaimAsync()).Messages).Status);

        await AddAsync(new OutboxMessage(Kind, "cancelled"));
        var cancelled = await RowAsync("cancelled");
        Assert.True(await AdminAsync(admin => admin.CancelAsync(cancelled.Id, Ct)));

        await AddAsync(new OutboxMessage(Kind, "pending"));

        var found = new Dictionary<string, OutboxMessageStatus>();
        foreach (var row in await RowsAsync())
        {
            var message = await AdminAsync(admin => admin.FindAsync(row.Id, Ct));
            Assert.NotNull(message);
            Assert.Equal(row.Id, message.Id);
            found.Add(message.RecordRef, message.Status);
        }

        Assert.Equal(
            new Dictionary<string, OutboxMessageStatus>
            {
                ["pending"] = OutboxMessageStatus.Pending,
                ["completed"] = OutboxMessageStatus.Completed,
                ["rejected"] = OutboxMessageStatus.Rejected,
                ["parked"] = OutboxMessageStatus.Parked,
                ["expired"] = OutboxMessageStatus.Expired,
                ["cancelled"] = OutboxMessageStatus.Cancelled,
            },
            found);

        Assert.Null(await AdminAsync(admin => admin.FindAsync(Guid.NewGuid(), Ct)));
    }

    [Fact]
    public async Task A_message_found_by_its_id_is_the_entry_the_list_returns_for_it()
    {
        await AddAsync(new OutboxMessage(Kind, "order-1") { UniqueKey = "order-1", Priority = 2 });
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var (message, token) = await ClaimOneAsync(maxAttempts: 3);
            Time.Advance(TimeSpan.FromSeconds(1));
            await FailAsync(message.Id, token, $"failure {attempt}", maxAttempts: 3);
        }

        var listed = Assert.Single((await ListAsync(new OutboxQuery(OutboxMessageStatus.Parked))).Items);
        Assert.Equal(["failure 1", "failure 2", "failure 3"], listed.Errors.Select(error => error.Error));

        var found = await AdminAsync(admin => admin.FindAsync(listed.Id, Ct));
        Assert.Equivalent(listed, found, strict: true);
    }

    private const string OtherKind = "invoice.file";

    /// <summary>Claims every due message of a kind and fails each with no attempts left, so all park in one instant.</summary>
    private async Task ParkAllDueAsync(string kind)
    {
        var batch = await ClaimAsync(kind, maxAttempts: 1);
        foreach (var message in batch.Messages)
        {
            Assert.Equal(FailOutcome.Parked, await FailAsync(message.Id, batch.Token, "down", maxAttempts: 1));
        }
    }

    private Task<OutboxPage> ListAsync(OutboxQuery query, int page = 1) =>
        AdminAsync(admin => admin.ListAsync(query, page, Ct));

    private Task<T> AdminAsync<T>(Func<IOutboxAdmin, Task<T>> work) =>
        InScopeAsync(scope => work(scope.GetRequiredService<IOutboxAdmin>()));
}
