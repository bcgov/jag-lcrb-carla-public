using Portal.Host.Http;

namespace Portal.UnitTests.Http;

public class CorrelationIdTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("7ec95140-99cc-4f1a-9a02-7adab30178c3")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123")]
    public void Safe_id_is_kept(string id) => Assert.Equal(id, CorrelationId.From(id));

    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("a\nb")]
    [InlineData("a@b.c")]
    [InlineData("é")]
    [InlineData("one,two")]
    [InlineData("01234567890123456789012345678901234567890123456789012345678901234")]
    public void Missing_or_unsafe_id_is_replaced(string id) =>
        Assert.True(Guid.TryParse(CorrelationId.From(id), out _));
}
