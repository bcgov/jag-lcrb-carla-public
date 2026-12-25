using Portal.Platform.Data;

namespace Portal.TestSupport.Fakes;

// Keeps rows in memory and answers queries as Dataverse does. It does not know which columns are real.
// Joins: the test puts the joined value in the row, with the key "alias.column".
public sealed class FakeRecordStore : IRecordStore
{
    // The real store saves bulk writes in batches of this size; each batch is all or nothing.
    private const int BatchSize = 1000;

    // The real store reads one page only.
    private const int PageSize = 5000;

    private readonly List<Record> rows = [];
    private readonly Dictionary<(string Table, string Column), RecordOption[]> options = [];

    public void Add(params Record[] records)
    {
        RequireKnownValues(records);
        rows.AddRange(records.Select(WithoutNulls));
    }

    public void SetOptions(string table, string column, params RecordOption[] values) =>
        options[(table, column)] = values;

    public IReadOnlyList<Record> Rows(string table) => [.. rows.Where(row => row.Table == table)];

    public Task<IReadOnlyList<Record>> QueryAsync(
        RecordQuery query,
        CancellationToken cancellationToken
    )
    {
        // Before the filter, so a wrong value is an error also when there are no rows.
        var conditions = query
            .Conditions.Select(condition =>
                (condition, Wanted: condition.Values.Select(Wanted).ToArray())
            )
            .ToList();
        IEnumerable<Record> found =
        [
            .. Rows(query.Table)
                .Where(row => conditions.All(item => Matches(row, item.condition, item.Wanted))),
        ];
        if (query.Top is null && found.Count() > PageSize)
        {
            throw new InvalidOperationException(
                $"The read of {query.Table} has more than one page; use Take or a narrower filter"
            );
        }

        // The sort is stable, so the first sort column goes last.
        foreach (var sort in query.Sorts.Reverse())
        {
            found = sort.Descending
                ? found.OrderByDescending(row => ValueOf(row, sort.Column), Order)
                : found.OrderBy(row => ValueOf(row, sort.Column), Order);
        }

        string[] columns =
        [
            .. query.Columns,
            .. query.Joins.SelectMany(join => join.Columns.Select(name => $"{join.Alias}.{name}")),
        ];
        return Task.FromResult<IReadOnlyList<Record>>([
            .. found.Take(query.Top ?? int.MaxValue).Select(row => Only(row, columns)),
        ]);
    }

    // Reads the rows each time; the real cache has its own tests.
    public Task<IReadOnlyList<Record>> QueryCachedAsync(
        RecordQuery query,
        CancellationToken cancellationToken
    ) => QueryAsync(query, cancellationToken);

    public Task<IReadOnlyList<RecordOption>> GetOptionsAsync(
        string table,
        string column,
        CancellationToken cancellationToken
    ) =>
        options.TryGetValue((table, column), out var values)
            ? Task.FromResult<IReadOnlyList<RecordOption>>(values)
            : throw new InvalidOperationException(
                $"No options for {table}.{column}; add them with {nameof(SetOptions)}"
            );

    public Task CreateAsync(Record record, CancellationToken cancellationToken)
    {
        if (record.Id == Guid.Empty)
        {
            throw new ArgumentException("Set the record ID so a repeat is safe", nameof(record));
        }

        if (IndexOf(record) < 0)
        {
            Add(record);
        }

        return Task.CompletedTask;
    }

    public Task CreateManyAsync(IReadOnlyList<Record> records, CancellationToken cancellationToken)
    {
        RequireOneTable(records);
        foreach (var batch in records.Chunk(BatchSize))
        {
            Record[] created =
            [
                .. batch.Select(record =>
                    record.Id == Guid.Empty ? record with { Id = Guid.NewGuid() } : record
                ),
            ];
            if (
                created.Any(record => IndexOf(record) >= 0)
                || created.DistinctBy(record => record.Id).Count() != created.Length
            )
            {
                throw new InvalidOperationException("A record with this ID exists");
            }

            Add(created);
        }

        return Task.CompletedTask;
    }

    public Task UpdateManyAsync(IReadOnlyList<Record> records, CancellationToken cancellationToken)
    {
        RequireOneTable(records);
        foreach (var batch in records.Chunk(BatchSize))
        {
            RequireKnownValues(batch);
            if (batch.Any(record => IndexOf(record) < 0))
            {
                throw new InvalidOperationException("A record to update does not exist");
            }

            foreach (var record in batch)
            {
                Update(record);
            }
        }

        return Task.CompletedTask;
    }

    private void Update(Record record)
    {
        var index = IndexOf(record);
        var values = rows[index].Values.ToDictionary();
        foreach (var (column, value) in record.Values)
        {
            values[column] = value;
        }

        rows[index] = WithoutNulls(record with { Values = values });
    }

    private static readonly Comparer<object?> Order = Comparer<object?>.Create(Compare);

    private static bool Matches(Record row, QueryCondition condition, object[] wanted)
    {
        // A null check needs no comparison, so it accepts every column type.
        var hasValue = RawValueOf(row, condition.Column) is not null;
        return condition.Operator switch
        {
            Condition.Null => !hasValue,
            Condition.NotNull => hasValue,
            _ when !hasValue => false,
            Condition.Equal or Condition.In => wanted.Any(item =>
                Compare(ValueOf(row, condition.Column), item) == 0
            ),
            Condition.Between => Compare(ValueOf(row, condition.Column), wanted[0]) >= 0
                && Compare(ValueOf(row, condition.Column), wanted[1]) <= 0,
            _ => throw new ArgumentOutOfRangeException(nameof(condition)),
        };
    }

    private static object Wanted(object? value) =>
        Comparable(value) ?? throw new ArgumentException("Use Condition.Null for a null value");

    private static object? ValueOf(Record row, string column) =>
        Comparable(RawValueOf(row, column));

    // The ID column of a Dataverse table is the table name and "id".
    private static object? RawValueOf(Record row, string column) =>
        row.Values.GetValueOrDefault(column) ?? (column == $"{row.Table}id" ? row.Id : null);

    private static int Compare(object? left, object? right) =>
        (left, right) switch
        {
            (null, null) => 0,
            (null, _) => -1,
            (_, null) => 1,
            (string a, string b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase),
            (decimal a, decimal b) => a.CompareTo(b),
            (DateTime a, DateTime b) => a.CompareTo(b),
            _ => throw new ArgumentException(
                $"Cannot compare {left.GetType().Name} with {right.GetType().Name}"
            ),
        };

    // Dataverse compares an option by its number, a link by its ID and a date in whole UTC seconds.
    private static object? Comparable(object? value) =>
        value switch
        {
            null or string => value,
            bool flag => flag ? 1m : 0m,
            int or long or decimal or double => Convert.ToDecimal(value),
            OptionValue option => (decimal)option.Value,
            MoneyValue money => money.Amount,
            Guid id => id.ToString(),
            RecordLink link => link.Id.ToString(),
            DateTime { Kind: DateTimeKind.Unspecified } => throw new ArgumentException(
                "Give a UTC or local DateTime, not an unspecified one"
            ),
            DateTime time => new DateTime(
                time.ToUniversalTime().Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond,
                DateTimeKind.Utc
            ),
            _ => throw new NotSupportedException($"Cannot compare a {value.GetType().Name}"),
        };

    private static Record Only(Record row, string[] columns)
    {
        var values = row
            .Values.Where(pair => columns.Contains(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        var idColumn = $"{row.Table}id";
        if (columns.Contains(idColumn))
        {
            values[idColumn] = row.Id;
        }

        return row with
        {
            Values = values,
        };
    }

    // Dataverse leaves out a column that has no value.
    private static Record WithoutNulls(Record record) =>
        record with
        {
            Values = record.Values.Where(pair => pair.Value is not null).ToDictionary(),
        };

    // The value types that the real store can send.
    private static void RequireKnownValues(IEnumerable<Record> records)
    {
        var unknown = records
            .SelectMany(record => record.Values.Values)
            .FirstOrDefault(value =>
                value
                    is not (
                        null
                        or string
                        or bool
                        or int
                        or long
                        or decimal
                        or double
                        or DateTime
                        or Guid
                        or RecordLink
                        or OptionValue
                        or IEnumerable<OptionValue>
                        or MoneyValue
                    )
            );
        if (unknown is not null)
        {
            throw new NotSupportedException($"Record value type {unknown.GetType().Name}");
        }
    }

    private static void RequireOneTable(IReadOnlyList<Record> records)
    {
        if (records.DistinctBy(record => record.Table).Count() > 1)
        {
            throw new ArgumentException("All records must be in one table", nameof(records));
        }
    }

    private int IndexOf(Record record) =>
        rows.FindIndex(row => row.Table == record.Table && row.Id == record.Id);
}
