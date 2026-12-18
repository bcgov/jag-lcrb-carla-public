using Portal.Platform.Data;

namespace Portal.UnitTests.Dataverse;

public class RecordQueryTests
{
    [Fact]
    public void Query_without_columns_fails() =>
        Assert.Throws<ArgumentException>(() => new RecordQuery("adoxio_licencetype"));

    [Fact]
    public void Join_without_columns_fails() =>
        Assert.Throws<ArgumentException>(() =>
            new RecordQuery("adoxio_applicationtype", "adoxio_name").Join(
                "adoxio_licencetype",
                "adoxio_licencetypeid",
                "adoxio_licencetype",
                "type",
                []
            )
        );

    [Theory]
    [InlineData(Condition.Equal, 0)]
    [InlineData(Condition.In, 0)]
    [InlineData(Condition.Null, 1)]
    [InlineData(Condition.Between, 1)]
    public void Condition_with_wrong_number_of_values_fails(Condition op, int count) =>
        Assert.Throws<ArgumentException>(() =>
            new RecordQuery("adoxio_licences", "adoxio_name").Where(
                "adoxio_name",
                op,
                Enumerable.Repeat<object?>("x", count).ToArray()
            )
        );
}
