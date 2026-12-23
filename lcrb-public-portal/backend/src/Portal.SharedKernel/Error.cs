namespace Portal.SharedKernel;

public enum ErrorKind
{
    Validation,
    Forbidden,
    NotFound,
    Conflict,
}

// The message goes to the user, so it holds no internal data.
public sealed record Error
{
    private Error(ErrorKind kind, string message) => (Kind, Message) = (kind, message);

    public ErrorKind Kind { get; }
    public string Message { get; }
    public IReadOnlyDictionary<string, string[]> Fields { get; private init; } =
        new Dictionary<string, string[]>();

    // Field name to its messages.
    public static Error Validation(IReadOnlyDictionary<string, string[]> fields) =>
        new(ErrorKind.Validation, "Some fields are not valid.") { Fields = fields };

    public static Error Forbidden(string message) => new(ErrorKind.Forbidden, message);

    public static Error NotFound(string message) => new(ErrorKind.NotFound, message);

    public static Error Conflict(string message) => new(ErrorKind.Conflict, message);
}
