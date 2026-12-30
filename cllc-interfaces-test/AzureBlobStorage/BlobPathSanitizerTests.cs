using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Utilities;
using Xunit;

namespace AzureBlobStorage.Tests;

public class BlobPathSanitizerTests
{
    [Theory]
    [InlineData("application", "adoxio_application")]
    [InlineData("ADOXIO_APPLICATION", "adoxio_application")]
    [InlineData("special event", "adoxio_specialevent")]
    [InlineData("Worker Qualification", "adoxio_worker")]
    [InlineData("licence", "adoxio_licences")]
    [InlineData("incident", "incident")]
    [InlineData("CustomEntity", "CustomEntity")]
    public void EntityAliasesUseCanonicalPrefixes(string entity, string expected)
        => Assert.Equal(expected, DynamicsEntityConstants.GetEntityPrefix(entity));

    [Theory]
    [InlineData("A#B%[C]...", null, "A-B--C-")]
    [InlineData("A.B", "contravention", "A-B")]
    [InlineData("A.B", "adoxio_enforcementaction", "A-B")]
    [InlineData("O'Brien & Co.", "account", "O'Brien & Co")]
    [InlineData("A\\B/C", "account", "A-B-C")]
    public void SanitizationIsIndependentOfOperatingSystem(string input, string? entity, string expected)
        => Assert.Equal(expected, BlobPathSanitizer.RemoveInvalidCharacters(input, entity));

    [Fact]
    public void NestedFolderSanitizationPreservesOnlyExplicitSeparators()
    {
        Assert.Equal("Parent/A-B", BlobPathSanitizer.FixFolderName("Parent/A#B", preservePathSeparators: true));
        Assert.Equal("Parent-A-B", BlobPathSanitizer.FixFolderName("Parent/A#B"));
        Assert.Equal("A-B", BlobPathSanitizer.SanitizeSlashes("A///B"));
    }

    [Fact]
    public void FileNameIsTruncatedToExactSegmentLimitWithExtension()
    {
        var result = BlobPathSanitizer.GetTruncatedFileName(new string('x', 150) + ".pdf", "account", "folder");
        Assert.Equal(new string('x', 124) + ".pdf", result);
        Assert.Equal(128, result.Length);
    }

    [Fact]
    public void FileNameHonorsExactTotalPathLimit()
    {
        var folder = new string('a', 100) + "/" + new string('b', 100);
        var result = BlobPathSanitizer.GetTruncatedFileName(new string('x', 100) + ".pdf", "account", folder);
        Assert.Equal(260, $"/account/{folder}/{result}".Length);
        Assert.EndsWith(".pdf", result);
    }

    [Fact]
    public void TruncationDoesNotSplitSurrogatePairs()
    {
        var text = "a" + char.ConvertFromUtf32(0x1F600) + "b";
        Assert.Equal("a", BlobPathSanitizer.Truncate(text, 2));
        Assert.Equal("a", BlobPathSanitizer.FixFileName(text, 2));
    }

    [Fact]
    public void ImpossibleBudgetsFailInsteadOfDroppingExtensionsOrGuids()
    {
        Assert.Throws<ArgumentException>(() => BlobPathSanitizer.FixFileName("name.pdf", 4));
        Assert.Throws<ArgumentException>(() => BlobPathSanitizer.BuildFolderNameFromSegment("Name", Guid.Empty.ToString(), 33));
    }

    [Fact]
    public void ReservedTruncatedMarkerCannotBeCreated()
    {
        Assert.Throws<ArgumentException>(() => BlobPathSanitizer.ValidateKeyLength("account/.folder", 128, 260));
    }

    [Fact]
    public void LegacySitesPrefixIsNotAReservedBlobKey()
    {
        Assert.Equal("sites/legacy/account/folder", BlobPathSanitizer.GetFolderKey("sites", "legacy/account/folder"));
    }

    [Fact]
    public void FolderKeyEnforcesAzureBlobPathLengthLimits()
    {
        var folder = new string('a', 129);
        Assert.Throws<ArgumentException>(() => BlobPathSanitizer.GetFolderKey("account", folder));
    }

    [Fact]
    public void GuidSuffixIsNormalizedAndPreservedOnTruncation()
    {
        const string guid = "12345678-90ab-cdef-1234-567890abcdef";
        Assert.Equal("1234567890ABCDEF1234567890ABCDEF", BlobPathSanitizer.SanitizeGuid(guid));
        var name = BlobPathSanitizer.BuildFolderNameFromSegment(new string('x', 200), guid);
        Assert.Equal(128, name.Length);
        Assert.Equal(new string('x', 95) + "_1234567890ABCDEF1234567890ABCDEF", name);
    }

    [Theory]
    [InlineData("/account/My%20Folder/O%27Brien.pdf", "account/My Folder/O'Brien.pdf")]
    [InlineData("account/folder/file.pdf", "account/folder/file.pdf")]
    [InlineData("/sites/legacy/account/folder/file.pdf", "account/folder/file.pdf")]
    public void RelativeUrlsAreDecodedExactlyOnce(string url, string expected)
        => Assert.Equal(expected, BlobPathSanitizer.ParseBlobKeyFromServerRelativeUrl(url));

    [Theory]
    [InlineData("https://other.invalid/documents/file.pdf")]
    [InlineData("//account/file.pdf")]
    [InlineData("/account/../file.pdf")]
    [InlineData("/account/%2e%2e/file.pdf")]
    [InlineData("/account/folder%2ffile.pdf")]
    [InlineData("/account/%252e%252e/file.pdf")]
    [InlineData("/account//file.pdf")]
    [InlineData("/account/folder/.folder")]
    [InlineData("/account/folder/.FOLDER")]
    [InlineData("/account/folder/file.pdf?secret=x")]
    public void AmbiguousPathsAreRejected(string url)
        => Assert.Throws<ArgumentException>(() => BlobPathSanitizer.ParseBlobKeyFromServerRelativeUrl(url));

    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData(".folder")]
    [InlineData("...")]
    [InlineData(" ")]
    public void InvalidOrReservedNamesAreRejected(string name)
        => Assert.Throws<ArgumentException>(() => BlobPathSanitizer.FixFileName(name, 128));
}
