namespace Portal.Platform.Data;

// Data port for modules; the Dataverse integration implements it.
public interface IRecordStore
{
    Task<IReadOnlyList<Record>> QueryAsync(RecordQuery query, CancellationToken cancellationToken);

    // Fixed reference data queries only: rows are kept for the configured cache time.
    Task<IReadOnlyList<Record>> QueryCachedAsync(
        RecordQuery query,
        CancellationToken cancellationToken
    );

    // Option values and labels of a choice column; cached like reference data.
    Task<IReadOnlyList<RecordOption>> GetOptionsAsync(
        string table,
        string column,
        CancellationToken cancellationToken
    );

    // Safe to repeat: the caller sets Record.Id, and a repeat of the same create succeeds.
    Task CreateAsync(Record record, CancellationToken cancellationToken);

    Task CreateManyAsync(IReadOnlyList<Record> records, CancellationToken cancellationToken);

    Task UpdateManyAsync(IReadOnlyList<Record> records, CancellationToken cancellationToken);
}
