using System.Text.RegularExpressions;

namespace Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Utilities;

public static class BlobPathSanitizer
{
    public const string FolderMarker = ".folder";
    public const int NestedPathLimit = 160;
    public const int ReservedFileNameLength = 30;
    private const string InvalidCharacters = "~#%*[]{}:<>?/\\|\"";

    public static string SanitizeSlashes(string input) => Regex.Replace(input, "/+", "-");

    public static string RemoveInvalidCharacters(string filename, string? entityName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);

        var prefix = entityName == null ? null : DynamicsEntityConstants.GetEntityPrefix(entityName);
        var replaceDots = prefix is "adoxio_enforcementaction" or "adoxio_contravention";

        return new string(filename.Select(c => char.IsControl(c) || InvalidCharacters.Contains(c) || (replaceDots && c == '.')
            ? '-' : c).ToArray()).TrimEnd('.');
    }

    public static string FixFolderName(string folderNameOrPath, string? entityName = null, bool preservePathSeparators = false)
    {
        ArgumentNullException.ThrowIfNull(folderNameOrPath);
        if (folderNameOrPath.Length == 0)
        {
            return string.Empty;
        }
        var segments = preservePathSeparators ? folderNameOrPath.Split('/') : new[] { folderNameOrPath };
        return string.Join("/", segments.Select(segment => FixSegment(segment, entityName)));
    }

    public static string FixSegment(string value, string? entityName = null)
    {
        ValidateSegment(value);
        var result = RemoveInvalidCharacters(value, entityName);
        ValidateSegment(result);
        return result;
    }

    public static string FixFileName(string filename, int maxLength, string? entityName = null)
    {
        var result = FixSegment(filename, entityName);
        if (maxLength < 1)
        {
            throw new ArgumentException("The folder path leaves no room for a filename.", nameof(maxLength));
        }
        if (result.Length <= maxLength)
        {
            return result;
        }
        var extension = Path.GetExtension(result);
        if (extension.Length >= maxLength)
        {
            throw new ArgumentException("The folder path leaves no room for a filename and its extension.", nameof(filename));
        }
        result = Truncate(result[..^extension.Length], maxLength - extension.Length) + extension;
        ValidateSegment(result);
        return result;
    }

    public static string GetTruncatedFileName(string fileName, string entityPrefix, string folderName,
        int maxSegmentLength = 128, int maxTotalLength = 260)
    {
        var parent = GetFolderKey(entityPrefix, folderName, maxSegmentLength, maxTotalLength);
        return FixFileName(fileName, Math.Min(maxSegmentLength, maxTotalLength - parent.Length - 2));
    }

    public static string GetFolderKey(string entityName, string folderName, int maxSegmentLength = 128, int maxTotalLength = 260)
    {
        var entity = FixSegment(DynamicsEntityConstants.GetEntityPrefix(entityName));
        var folder = FixFolderName(folderName, entity, preservePathSeparators: true);
        var key = string.IsNullOrEmpty(folder) ? entity : $"{entity}/{folder}";
        ValidateKeyLength(key, maxSegmentLength, maxTotalLength);
        return key;
    }

    public static void ValidateKeyLength(string key, int maxSegmentLength, int maxTotalLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var segments = key.Split('/');
        foreach (var segment in segments)
        {
            ValidateSegment(segment);
        }
        if (segments[0].Equals("sites", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The 'sites' prefix is reserved for legacy SharePoint URLs.", nameof(key));
        }
        if (key.Length + 1 > maxTotalLength || segments.Any(s => s.Length > maxSegmentLength))
        {
            throw new ArgumentException("The path exceeds the configured SharePoint-compatible length limits.", nameof(key));
        }
    }

    public static string SanitizeGuid(string guid)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(guid);
        if (!Guid.TryParse(guid, out var parsed))
        {
            throw new ArgumentException("A valid folder GUID is required.", nameof(guid));
        }
        return parsed.ToString("N").ToUpperInvariant();
    }

    public static string BuildFolderNameFromSegment(string folderNameSegment, string folderGuidSegment,
        int maxSegmentLength = 128, string? entityName = null)
    {
        var guid = SanitizeGuid(folderGuidSegment);
        var name = FixSegment(SanitizeSlashes(folderNameSegment), entityName);
        var nameBudget = maxSegmentLength - guid.Length - 1;
        if (nameBudget < 1)
        {
            throw new ArgumentException("The folder path leaves no room for a name and GUID.", nameof(maxSegmentLength));
        }
        return $"{Truncate(name, nameBudget)}_{guid}";
    }

    public static string Truncate(string value, int length)
    {
        if (length < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }
        if (value.Length <= length)
        {
            return value;
        }
        if (char.IsHighSurrogate(value[length - 1]))
        {
            length--;
        }
        if (length == 0)
        {
            throw new ArgumentException("The path budget cannot fit the first character.", nameof(length));
        }
        return value[..length];
    }

    public static string BuildServerRelativeUrl(string blobKey) => "/" + blobKey;

    public static string ParseBlobKeyFromServerRelativeUrl(string serverRelativeUrl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serverRelativeUrl);
        if (serverRelativeUrl.Contains("://", StringComparison.Ordinal) || serverRelativeUrl.StartsWith("//", StringComparison.Ordinal))
        {
            throw new ArgumentException("Use a server-relative path, not an absolute URL.", nameof(serverRelativeUrl));
        }

        var path = serverRelativeUrl.StartsWith('/') ? serverRelativeUrl[1..] : serverRelativeUrl;
        var segments = path.Split('/').Select(segment => Uri.UnescapeDataString(segment)).ToArray();
        // Accept the legacy site prefix only at the start; never resolve an arbitrary remote URL.
        if (segments.Length >= 4 && segments[0].Equals("sites", StringComparison.OrdinalIgnoreCase))
        {
            ValidateSegment(segments[1]);
            segments = segments[2..];
        }
        foreach (var segment in segments)
        {
            ValidateSegment(segment);
            if (segment.IndexOfAny(new[] { '/', '\\', '?', '#', ':', '%' }) >= 0)
            {
                throw new ArgumentException("The path contains an ambiguous or invalid encoded segment.", nameof(serverRelativeUrl));
            }
        }
        return string.Join("/", segments);
    }

    private static void ValidateSegment(string segment)
    {
        if (string.IsNullOrWhiteSpace(segment) || segment is "." or ".."
            || segment.Equals(FolderMarker, StringComparison.OrdinalIgnoreCase) || segment.Any(char.IsControl))
        {
            throw new ArgumentException("Path segments must be nonempty and cannot be traversal or reserved folder markers.", nameof(segment));
        }
    }
}
