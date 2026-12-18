namespace Portal.Platform.Data;

// Values are null, string, bool, int, long, decimal, double, DateTime, Guid, RecordLink, OptionValue or MoneyValue.
// Joined columns are keyed "alias.column".
public sealed record Record(string Table, Guid Id, IReadOnlyDictionary<string, object?> Values);

public readonly record struct RecordLink(string Table, Guid Id);

public readonly record struct OptionValue(int Value);

public readonly record struct MoneyValue(decimal Amount);

public sealed record RecordOption(int Value, string Label);
