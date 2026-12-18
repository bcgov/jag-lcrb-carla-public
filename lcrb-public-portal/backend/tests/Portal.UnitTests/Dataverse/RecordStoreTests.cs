using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using Portal.Platform.Data;

namespace Portal.UnitTests.Dataverse;

public class RecordStoreTests
{
    private static readonly RecordQuery LicenceTypes = new(
        "adoxio_licencetype",
        "adoxio_licencetypeid",
        "adoxio_name"
    );

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Joined_read_is_one_call_and_maps_values()
    {
        var store = new Store();
        var typeId = Guid.NewGuid();
        var row = new Entity("adoxio_applicationtype", Guid.NewGuid())
        {
            ["adoxio_name"] = "Transfer",
            ["adoxio_licencetype"] = new EntityReference("adoxio_licencetype", typeId),
            ["statecode"] = new OptionSetValue(0),
            ["adoxio_fee"] = new Money(150m),
            ["type.adoxio_name"] = new AliasedValue(
                "adoxio_licencetype",
                "adoxio_name",
                "Cannabis"
            ),
        };
        store.Service.OnQuery = _ => new EntityCollection([row]);

        var records = await store.Records.QueryAsync(
            new RecordQuery("adoxio_applicationtype", "adoxio_name", "adoxio_licencetype").Join(
                "adoxio_licencetype",
                "adoxio_licencetypeid",
                "adoxio_licencetype",
                "type",
                ["adoxio_name"]
            ),
            Token
        );

        var fetch = Assert.IsType<FetchExpression>(Assert.Single(store.Service.Calls));
        Assert.Contains("<link-entity name=\"adoxio_licencetype\"", fetch.Query);
        var record = Assert.Single(records);
        Assert.Equal("Transfer", record.Values["adoxio_name"]);
        Assert.Equal(
            new RecordLink("adoxio_licencetype", typeId),
            record.Values["adoxio_licencetype"]
        );
        Assert.Equal(new OptionValue(0), record.Values["statecode"]);
        Assert.Equal(new MoneyValue(150m), record.Values["adoxio_fee"]);
        Assert.Equal("Cannabis", record.Values["type.adoxio_name"]);
    }

    [Fact]
    public async Task Read_with_more_than_one_page_fails()
    {
        var store = new Store();
        store.Service.OnQuery = _ => new EntityCollection { MoreRecords = true };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.Records.QueryAsync(LicenceTypes, Token)
        );
    }

    [Fact]
    public async Task Cached_read_calls_once_until_expiry_or_clear()
    {
        var store = new Store();

        await store.Records.QueryCachedAsync(LicenceTypes, Token);
        await store.Records.QueryCachedAsync(LicenceTypes, Token);
        Assert.Single(store.Service.Calls);

        store.Time.Now = store.Time.Now.AddMinutes(61);
        await store.Records.QueryCachedAsync(LicenceTypes, Token);
        Assert.Equal(2, store.Service.Calls.Count);

        store.Cache.Clear();
        await store.Records.QueryCachedAsync(LicenceTypes, Token);
        Assert.Equal(3, store.Service.Calls.Count);
    }

    [Fact]
    public async Task Failed_cached_read_is_not_kept()
    {
        var store = new Store();
        store.Service.OnQuery = _ => throw new TimeoutException();
        await Assert.ThrowsAsync<TimeoutException>(() =>
            store.Records.QueryCachedAsync(LicenceTypes, Token)
        );

        store.Service.OnQuery = _ => new EntityCollection();
        Assert.Empty(await store.Records.QueryCachedAsync(LicenceTypes, Token));
    }

    [Fact]
    public async Task Choice_options_are_read_once_and_cached()
    {
        var store = new Store();
        var choice = new PicklistAttributeMetadata
        {
            OptionSet = new OptionSetMetadata(
                new OptionMetadataCollection([
                    new OptionMetadata(new Label("Submitted", 1033), 845280000),
                ])
            ),
        };
        store.Service.OnExecute = _ => new RetrieveAttributeResponse
        {
            Results = { ["AttributeMetadata"] = choice },
        };

        await store.Records.GetOptionsAsync("adoxio_application", "statuscode", Token);
        var options = await store.Records.GetOptionsAsync(
            "adoxio_application",
            "statuscode",
            Token
        );

        Assert.Single(store.Service.Calls);
        Assert.Equal(new RecordOption(845280000, "Submitted"), Assert.Single(options));
    }
}
