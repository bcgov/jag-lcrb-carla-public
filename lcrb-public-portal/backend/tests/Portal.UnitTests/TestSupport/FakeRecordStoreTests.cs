using Portal.Platform.Data;
using Portal.TestSupport.Fakes;
using Record = Portal.Platform.Data.Record;

namespace Portal.UnitTests.TestSupport;

public class FakeRecordStoreTests
{
    private const string Table = "sample";

    private static readonly Guid Link = Guid.NewGuid();

    private readonly FakeRecordStore store = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Each row is a column value, the operator, the wanted values and the expected answer.
    public static TheoryData<object?, Condition, object?[], bool> Matches =>
        new()
        {
            { "Active", Condition.Equal, ["ACTIVE"], true },
            { "Active", Condition.Equal, ["Closed"], false },
            { null, Condition.Equal, ["Active"], false },
            { new OptionValue(1), Condition.Equal, [1], true },
            { new OptionValue(1), Condition.Equal, [new OptionValue(2)], false },
            { new RecordLink("account", Link), Condition.Equal, [Link], true },
            { new MoneyValue(5.5m), Condition.Equal, [5.5m], true },
            { true, Condition.Equal, [true], true },
            { true, Condition.Equal, [false], false },
            { 2, Condition.In, [1, 2], true },
            { 3, Condition.In, [1, 2], false },
            { null, Condition.Null, [], true },
            { 1, Condition.Null, [], false },
            { 1, Condition.NotNull, [], true },
            { null, Condition.NotNull, [], false },
            { 1, Condition.Between, [1, 3], true },
            { 3, Condition.Between, [1, 3], true },
            { 4, Condition.Between, [1, 3], false },
            { Utc(10), Condition.Between, [Utc(9), Utc(10)], true },
            { Utc(11), Condition.Between, [Utc(9), Utc(10)], false },
        };

    [Theory]
    [MemberData(nameof(Matches), DisableDiscoveryEnumeration = true)]
    public async Task Condition_selects_the_row(
        object? value,
        Condition condition,
        object?[] wanted,
        bool found
    )
    {
        store.Add(Row(("value", value)));

        var rows = await Query(new RecordQuery(Table, "value").Where("value", condition, wanted));

        Assert.Equal(found, rows.Count == 1);
    }

    [Fact]
    public async Task All_conditions_must_match_and_only_the_table_is_read()
    {
        store.Add(Row(("a", 1), ("b", 1)), Row(("a", 1), ("b", 2)));
        store.Add(Row(("a", 1), ("b", 2)) with { Table = "other" });

        var rows = await Query(
            new RecordQuery(Table, "b")
                .Where("a", Condition.Equal, 1)
                .Where("b", Condition.Equal, 2)
        );

        Assert.Equal(2, Assert.Single(rows).Values["b"]);
    }

    [Fact]
    public async Task Different_types_and_a_null_value_are_errors()
    {
        store.Add(Row(("value", 1)));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            Query(new RecordQuery(Table, "value").Where("value", Condition.Equal, "text"))
        );
        await Assert.ThrowsAsync<ArgumentException>(() =>
            Query(
                new RecordQuery(Table, "value").Where(
                    "value",
                    Condition.Equal,
                    new object?[] { null }
                )
            )
        );
    }

    public static TheoryData<object?> InvalidValues =>
        new() { (object?)null, new DateTime(2026, 1, 1) };

    [Theory]
    [MemberData(nameof(InvalidValues), DisableDiscoveryEnumeration = true)]
    public async Task Invalid_condition_value_is_an_error_with_no_rows(object? value) =>
        await Assert.ThrowsAsync<ArgumentException>(() =>
            Query(
                new RecordQuery(Table, "value").Where(
                    "value",
                    Condition.Equal,
                    new object?[] { value }
                )
            )
        );

    [Fact]
    public async Task Null_check_accepts_a_multi_select_column()
    {
        store.Add(Row(("choices", new List<OptionValue> { new(1), new(2) })));

        Assert.Single(
            await Query(new RecordQuery(Table, "choices").Where("choices", Condition.NotNull))
        );
        Assert.Empty(
            await Query(new RecordQuery(Table, "choices").Where("choices", Condition.Null))
        );
    }

    [Fact]
    public async Task Rows_come_in_the_sort_order_up_to_the_limit()
    {
        store.Add(
            Row(("group", "b"), ("rank", 1)),
            Row(("group", "a"), ("rank", 1)),
            Row(("group", "a"), ("rank", 2)),
            Row(("group", null), ("rank", 9))
        );
        var query = new RecordQuery(Table, "group", "rank")
            .OrderBy("group")
            .OrderBy("rank", descending: true);

        Assert.Equal([9, 2, 1, 1], (await Query(query)).Select(row => row.Values["rank"]));
        Assert.Equal([9, 2], (await Query(query.Take(2))).Select(row => row.Values["rank"]));
    }

    [Fact]
    public async Task Read_with_no_limit_fails_above_one_page()
    {
        store.Add(Rows(5000));
        Assert.Equal(5000, (await Query(new RecordQuery(Table, "name"))).Count);

        store.Add(Row());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Query(new RecordQuery(Table, "name"))
        );
        Assert.Single(await Query(new RecordQuery(Table, "name").Take(1)));
    }

    [Fact]
    public async Task Write_with_an_unknown_value_type_changes_nothing()
    {
        var row = Row(("name", "Old"));
        store.Add(row);
        var wrong = Row(("name", DayOfWeek.Monday));

        await Assert.ThrowsAsync<NotSupportedException>(() => store.CreateAsync(wrong, Token));
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            store.CreateManyAsync([Row(), wrong], Token)
        );
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            store.UpdateManyAsync([row with { Values = wrong.Values }], Token)
        );

        Assert.Equal("Old", Assert.Single(store.Rows(Table)).Values["name"]);
    }

    [Fact]
    public async Task Only_the_named_columns_with_a_value_come_back()
    {
        store.Add(Row(("name", "A"), ("empty", null), ("secret", "x"), ("type.name", "Joined")));

        var rows = await Query(
            new RecordQuery(Table, "name", "empty").Join("type", "id", "typeid", "type", ["name"])
        );

        Assert.Equal(["name", "type.name"], Assert.Single(rows).Values.Keys.Order());
    }

    [Fact]
    public async Task Row_is_found_by_its_id_column()
    {
        var row = Row(("name", "A"));
        store.Add(row, Row(("name", "B")));

        var found = Assert.Single(
            await Query(
                new RecordQuery(Table, "sampleid").Where("sampleid", Condition.Equal, row.Id)
            )
        );

        Assert.Equal(row.Id, found.Id);
        Assert.Equal(row.Id, found.Values["sampleid"]);
    }

    [Fact]
    public async Task Options_come_from_the_test()
    {
        store.SetOptions(Table, "status", new RecordOption(1, "Active"));

        var options = await store.GetOptionsAsync(Table, "status", Token);

        Assert.Equal("Active", Assert.Single(options).Label);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.GetOptionsAsync(Table, "other", Token)
        );
    }

    [Fact]
    public async Task Repeated_create_keeps_the_first_row()
    {
        var row = Row(("name", "First"));

        await store.CreateAsync(row, Token);
        await store.CreateAsync(row with { Values = Values(("name", "Second")) }, Token);

        Assert.Equal("First", Assert.Single(store.Rows(Table)).Values["name"]);
    }

    [Fact]
    public async Task Create_with_no_id_is_an_error() =>
        await Assert.ThrowsAsync<ArgumentException>(() =>
            store.CreateAsync(Row() with { Id = Guid.Empty }, Token)
        );

    [Fact]
    public async Task Bulk_create_with_one_bad_row_changes_nothing()
    {
        var row = Row();
        store.Add(row);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.CreateManyAsync([Row(), row], Token)
        );
        await Assert.ThrowsAsync<ArgumentException>(() =>
            store.CreateManyAsync([Row(), Row() with { Table = "other" }], Token)
        );

        Assert.Single(store.Rows(Table));
        await store.CreateManyAsync([Row(), Row()], Token);
        Assert.Equal(3, store.Rows(Table).Count);
    }

    [Fact]
    public async Task Update_changes_only_the_given_columns()
    {
        var row = Row(("name", "Old"), ("status", 1), ("note", "x"));
        store.Add(row);

        await store.UpdateManyAsync(
            [row with { Values = Values(("name", "New"), ("note", null)) }],
            Token
        );

        var values = Assert.Single(store.Rows(Table)).Values;
        Assert.Equal("New", values["name"]);
        Assert.Equal(1, values["status"]);
        Assert.DoesNotContain("note", values.Keys);
    }

    [Fact]
    public async Task Update_with_one_unknown_row_changes_nothing()
    {
        var row = Row(("name", "Old"));
        store.Add(row);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.UpdateManyAsync([row with { Values = Values(("name", "New")) }, Row()], Token)
        );

        Assert.Equal("Old", Assert.Single(store.Rows(Table)).Values["name"]);
    }

    [Fact]
    public async Task Failed_second_batch_of_a_create_keeps_the_first_batch()
    {
        var saved = Row();
        store.Add(saved);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.CreateManyAsync([.. Rows(1000), Row(), saved], Token)
        );

        Assert.Equal(1001, store.Rows(Table).Count);
    }

    [Fact]
    public async Task Failed_second_batch_of_an_update_keeps_the_first_batch()
    {
        var rows = Rows(1001);
        store.Add(rows);
        var changes = rows.Select(row => row with { Values = Values(("name", "New")) });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.UpdateManyAsync([.. changes, Row()], Token)
        );

        Assert.Equal(1000, store.Rows(Table).Count(row => row.Values.ContainsKey("name")));
    }

    private static Record[] Rows(int count) => [.. Enumerable.Range(0, count).Select(_ => Row())];

    private static DateTime Utc(int hour) => new(2026, 1, 1, hour, 0, 0, DateTimeKind.Utc);

    private static Record Row(params (string Column, object? Value)[] values) =>
        new(Table, Guid.NewGuid(), Values(values));

    private static Dictionary<string, object?> Values(
        params (string Column, object? Value)[] values
    ) => values.ToDictionary(pair => pair.Column, pair => pair.Value);

    private Task<IReadOnlyList<Record>> Query(RecordQuery query) => store.QueryAsync(query, Token);
}
