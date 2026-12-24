using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Portal.Platform.Data;
using Portal.Platform.Features;
using Portal.TestSupport.Hosting;
using Portal.TestSupport.Users;
using Record = Portal.Platform.Data.Record;

namespace Portal.IntegrationTests.TestSupport;

public sealed class PortalHostTests : IAsyncDisposable
{
    private readonly PortalHost host = new() { Samples = MapSamples };

    public static TheoryData<string> Roles => [.. TestUsers.All.Select(user => user.Role)];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => host.DisposeAsync();

    [Fact]
    public async Task Request_with_no_user_is_a_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(host.CreateClient(), "Police"));

    [Theory]
    [MemberData(nameof(Roles))]
    public async Task Each_user_opens_only_the_endpoint_of_the_own_role(string role)
    {
        var client = host.As(TestUsers.All.Single(user => user.Role == role));

        foreach (var other in TestUsers.All)
        {
            Assert.Equal(
                other.Role == role ? HttpStatusCode.OK : HttpStatusCode.Forbidden,
                await Status(client, other.Role)
            );
        }
    }

    [Fact]
    public async Task Endpoint_reads_and_writes_the_rows_of_the_test()
    {
        host.Records.Add(
            new Record(
                "sample",
                Guid.NewGuid(),
                new Dictionary<string, object?> { ["name"] = "First" }
            )
        );
        var client = host.CreateClient();

        var names = await client.GetFromJsonAsync<string[]>("/test/names", Token);
        var created = await client.PostAsync("/test/names/Second", null, Token);

        Assert.Equal(["First"], names!);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(
            ["First", "Second"],
            host.Records.Rows("sample").Select(r => r.Values["name"])
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Flags_of_the_test_reach_the_real_endpoint(bool on)
    {
        if (on)
        {
            host.Flags.TurnOn(FeatureFlags.AiAssistant);
        }

        var flags = await host.CreateClient()
            .GetFromJsonAsync<Dictionary<string, bool>>("/v1/features", Token);

        Assert.Equal(on, flags!["aiAssistant"]);
    }

    private static async Task<HttpStatusCode> Status(HttpClient client, string role) =>
        (await client.GetAsync($"/test/only/{role}", Token)).StatusCode;

    private static void MapSamples(IEndpointRouteBuilder app)
    {
        foreach (var user in TestUsers.All)
        {
            app.MapGet($"/test/only/{user.Role}", () => "ok")
                .RequireAuthorization(policy => policy.RequireRole(user.Role));
        }

        app.MapGet("/test/names", async (IRecordStore records, CancellationToken token) =>
            (await records.QueryAsync(new RecordQuery("sample", "name"), token)).Select(row =>
                row.Values["name"]
            )
        );
        app.MapPost(
            "/test/names/{name}",
            (string name, IRecordStore records, CancellationToken token) =>
                records.CreateAsync(
                    new Record(
                        "sample",
                        Guid.NewGuid(),
                        new Dictionary<string, object?> { ["name"] = name }
                    ),
                    token
                )
        );
    }
}
