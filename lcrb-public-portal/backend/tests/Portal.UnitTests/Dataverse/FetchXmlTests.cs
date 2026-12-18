using Portal.Integrations.Dataverse.Queries;
using Portal.Platform.Data;

namespace Portal.UnitTests.Dataverse;

public class FetchXmlTests
{
    private static readonly Guid Account = Guid.Parse("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void Query_with_join_conditions_sort_and_top_is_one_fetch()
    {
        var query = new RecordQuery("adoxio_licences", "adoxio_licencesid", "adoxio_name")
            .Where("adoxio_licencee", Condition.In, Account, new RecordLink("account", Account))
            .Where("statecode", Condition.Equal, new OptionValue(0))
            .Where(
                "adoxio_expirydate",
                Condition.Between,
                new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc)
            )
            .Where("adoxio_establishment", Condition.NotNull)
            .Where("adoxio_suspended", Condition.Null)
            .Join(
                "adoxio_licencetype",
                "adoxio_licencetypeid",
                "adoxio_licencetype",
                "type",
                ["adoxio_name"],
                outer: true
            )
            .OrderBy("adoxio_name")
            .OrderBy("createdon", descending: true)
            .Take(50);

        Assert.Equal(
            "<fetch top=\"50\"><entity name=\"adoxio_licences\">"
                + "<attribute name=\"adoxio_licencesid\" /><attribute name=\"adoxio_name\" />"
                + "<order attribute=\"adoxio_name\" descending=\"false\" /><order attribute=\"createdon\" descending=\"true\" />"
                + "<filter type=\"and\">"
                + "<condition attribute=\"adoxio_licencee\" operator=\"in\"><value>11111111-2222-3333-4444-555555555555</value><value>11111111-2222-3333-4444-555555555555</value></condition>"
                + "<condition attribute=\"statecode\" operator=\"eq\" value=\"0\" />"
                + "<condition attribute=\"adoxio_expirydate\" operator=\"between\"><value>2026-01-01T00:00:00Z</value><value>2026-12-31T00:00:00Z</value></condition>"
                + "<condition attribute=\"adoxio_establishment\" operator=\"not-null\" />"
                + "<condition attribute=\"adoxio_suspended\" operator=\"null\" />"
                + "</filter>"
                + "<link-entity name=\"adoxio_licencetype\" from=\"adoxio_licencetypeid\" to=\"adoxio_licencetype\" alias=\"type\" link-type=\"outer\"><attribute name=\"adoxio_name\" /></link-entity>"
                + "</entity></fetch>",
            FetchXml.From(query)
        );
    }

    [Fact]
    public void Values_are_escaped()
    {
        var xml = FetchXml.From(
            new RecordQuery("account", "name").Where("name", Condition.Equal, "A&B \"<x>\"")
        );

        Assert.Contains("value=\"A&amp;B &quot;&lt;x&gt;&quot;\"", xml);
    }

    [Fact]
    public void Equal_null_fails() =>
        Assert.Throws<ArgumentException>(() =>
            FetchXml.From(new RecordQuery("account", "name").Where("name", Condition.Equal, [null]))
        );

    [Fact]
    public void Dates_go_as_utc_whole_seconds()
    {
        var local = new DateTime(2026, 6, 1, 8, 30, 15, 900, DateTimeKind.Local);

        var xml = FetchXml.From(
            new RecordQuery("account", "name").Where("createdon", Condition.Equal, local)
        );

        Assert.Contains($"value=\"{local.ToUniversalTime():yyyy-MM-ddTHH:mm:ss}Z\"", xml);
    }

    [Fact]
    public void Unspecified_date_fails() =>
        Assert.Throws<ArgumentException>(() =>
            FetchXml.From(
                new RecordQuery("account", "name").Where(
                    "createdon",
                    Condition.Equal,
                    new DateTime(2026, 6, 1)
                )
            )
        );
}
