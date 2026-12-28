using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Portal.Platform.Features;

namespace Portal.IntegrationTests.Features;

public class FeatureEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Every_flag_has_a_field_and_is_off_by_default()
    {
        // Development has its own values, so use an environment with no settings file.
        var client = factory
            .WithWebHostBuilder(host => host.UseEnvironment("Production"))
            .CreateClient();

        var flags = await Get(client);

        Assert.Equal(
            FeatureFlags.All.Select(JsonNamingPolicy.CamelCase.ConvertName).Order(),
            flags.Keys.Order()
        );
        Assert.All(flags.Values, Assert.False);
    }

    [Fact]
    public async Task Development_has_the_assistant_on() =>
        Assert.True((await Get(factory.CreateClient()))["aiAssistant"]);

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
