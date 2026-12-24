using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Portal.Platform.Features;

namespace Portal.IntegrationTests.Features;

public class FeatureEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Every_flag_has_a_field_and_is_off_by_default()
    {
        var flags = await Get(factory.CreateClient());

        Assert.Equal(
            FeatureFlags.All.Select(JsonNamingPolicy.CamelCase.ConvertName).Order(),
            flags.Keys.Order()
        );
        Assert.All(flags.Values, Assert.False);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("", false)]
    public async Task Flag_follows_its_setting(string value, bool on)
    {
        var client = factory
            .WithWebHostBuilder(host => host.UseSetting("FeatureManagement:AiAssistant", value))
            .CreateClient();

        Assert.Equal(on, (await Get(client))["aiAssistant"]);
    }

    private static async Task<Dictionary<string, bool>> Get(HttpClient client) =>
        (
            await client.GetFromJsonAsync<Dictionary<string, bool>>(
                "/v1/features",
                TestContext.Current.CancellationToken
            )
        )!;
}
