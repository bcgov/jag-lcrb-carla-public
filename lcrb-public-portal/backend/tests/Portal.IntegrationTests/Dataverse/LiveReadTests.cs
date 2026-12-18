using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portal.Platform.Data;

namespace Portal.IntegrationTests.Dataverse;

// Reads the dev Dataverse; runs only when the DYNAMICS_* settings are in the environment. No writes.
[Trait("Category", "Live")]
public class LiveReadTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    public static TheoryData<string, string> ReferenceTables =>
        new()
        {
            { "adoxio_licencetype", "adoxio_licencetypeid" },
            { "adoxio_applicationtype", "adoxio_applicationtypeid" },
            { "adoxio_localgovindigenousnation", "adoxio_localgovindigenousnationid" },
            { "adoxio_policejurisdiction", "adoxio_policejurisdictionid" },
        };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [MemberData(nameof(ReferenceTables))]
    public async Task Reads_a_reference_list(string table, string idColumn)
    {
        var records = await Store()
            .QueryCachedAsync(
                new RecordQuery(table, idColumn, "adoxio_name").Where(
                    "statecode",
                    Condition.Equal,
                    0
                ),
                Token
            );

        Assert.NotEmpty(records);
        Assert.All(records, record => Assert.IsType<string>(record.Values["adoxio_name"]));
    }

    [Fact]
    public async Task Reads_application_types_with_their_licence_type_in_one_query()
    {
        var records = await Store()
            .QueryAsync(
                new RecordQuery("adoxio_applicationtype", "adoxio_name")
                    .Where("statecode", Condition.Equal, 0)
                    .Join(
                        "adoxio_licencetype",
                        "adoxio_licencetypeid",
                        "adoxio_licencetype",
                        "type",
                        ["adoxio_name"]
                    ),
                Token
            );

        Assert.Contains(records, record => record.Values.ContainsKey("type.adoxio_name"));
    }

    [Fact]
    public async Task Reads_choice_options()
    {
        var options = await Store().GetOptionsAsync("adoxio_application", "statuscode", Token);

        Assert.NotEmpty(options);
        Assert.All(options, option => Assert.False(string.IsNullOrEmpty(option.Label)));
    }

    private IRecordStore Store()
    {
        Assert.SkipWhen(
            Environment.GetEnvironmentVariable("DYNAMICS_APP_REG_CLIENT_ID") is null,
            "Dataverse settings are not set"
        );
        return factory.Services.GetRequiredService<IRecordStore>();
    }
}
