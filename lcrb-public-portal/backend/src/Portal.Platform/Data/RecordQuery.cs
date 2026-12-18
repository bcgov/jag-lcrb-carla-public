namespace Portal.Platform.Data;

public enum Condition
{
    Equal,
    In,
    Null,
    NotNull,
    Between,
}

public sealed record QueryCondition(
    string Column,
    Condition Operator,
    IReadOnlyList<object?> Values
);

public sealed record QuerySort(string Column, bool Descending);

public sealed record QueryJoin(
    string Table,
    string From,
    string To,
    string Alias,
    IReadOnlyList<string> Columns,
    bool Outer
);

// A read with named columns only; there is no all-columns option.
public sealed class RecordQuery
{
    private readonly List<QueryCondition> conditions = [];
    private readonly List<QueryJoin> joins = [];
    private readonly List<QuerySort> sorts = [];

    public RecordQuery(string table, params string[] columns)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);
        Table = table;
        Columns = RequireColumns(columns);
    }

    public string Table { get; }

    public IReadOnlyList<string> Columns { get; }

    public IReadOnlyList<QueryCondition> Conditions => conditions;

    public IReadOnlyList<QueryJoin> Joins => joins;

    public IReadOnlyList<QuerySort> Sorts => sorts;

    public int? Top { get; private set; }

    public RecordQuery Where(string column, Condition op, params object?[] values)
    {
        var expected = op switch
        {
            Condition.Equal => values.Length == 1,
            Condition.In => values.Length > 0,
            Condition.Null or Condition.NotNull => values.Length == 0,
            Condition.Between => values.Length == 2,
            _ => false,
        };
        if (!expected)
        {
            throw new ArgumentException($"Wrong number of values for {op}", nameof(values));
        }

        conditions.Add(new QueryCondition(column, op, values));
        return this;
    }

    // Joins the table whose column "from" matches the column "to" of this table.
    public RecordQuery Join(
        string table,
        string from,
        string to,
        string alias,
        string[] columns,
        bool outer = false
    )
    {
        joins.Add(new QueryJoin(table, from, to, alias, RequireColumns(columns), outer));
        return this;
    }

    public RecordQuery OrderBy(string column, bool descending = false)
    {
        sorts.Add(new QuerySort(column, descending));
        return this;
    }

    public RecordQuery Take(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        Top = count;
        return this;
    }

    private static string[] RequireColumns(string[] columns) =>
        columns.Length > 0 && columns.All(column => !string.IsNullOrWhiteSpace(column))
            ? columns
            : throw new ArgumentException("Name the columns to read", nameof(columns));
}
