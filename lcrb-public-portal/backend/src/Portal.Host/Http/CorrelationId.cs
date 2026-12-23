namespace Portal.Host.Http;

internal static class CorrelationId
{
    public const string Header = "X-Correlation-Id";

    private const int MaxLength = 64;

    // The caller's ID goes into the logs, so only a short ID with safe characters is kept.
    public static string From(string id) =>
        id.Length is > 0 and <= MaxLength
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            ? id
            : Guid.NewGuid().ToString();
}
