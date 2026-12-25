using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Portal.Platform.Features;
using Portal.TestSupport.Hosting;

namespace Portal.IntegrationTests.Features;

public class FeatureGateTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Valid = """{"name":"a"}""";

    [Theory]
    [InlineData(Valid)]
    [InlineData("{bad")]
    [InlineData("")]
    public async Task Disabled_feature_is_a_404_for_any_body(string json)
    {
        var response = await Post("false", json);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)
        );
        Assert.Equal(
            response.Headers.GetValues("X-Correlation-Id").Single(),
            body.RootElement.GetProperty("correlationId").GetString()
        );
    }

    [Theory]
    [InlineData(Valid, HttpStatusCode.OK)]
    [InlineData("{bad", HttpStatusCode.BadRequest)]
    public async Task Enabled_feature_answers_as_usual(string json, HttpStatusCode status) =>
        Assert.Equal(status, (await Post("true", json)).StatusCode);

    private Task<HttpResponseMessage> Post(string flag, string json) =>
        factory
            .WithWebHostBuilder(host =>
                host.UseSetting("FeatureManagement:AiAssistant", flag)
                    .ConfigureServices(services =>
                        services.AddSingleton<IStartupFilter>(new SampleEndpoints(MapGated))
                    )
            )
            .CreateClient()
            .PostAsync(
                "/test/gated/item",
                new StringContent(json, Encoding.UTF8, "application/json"),
                TestContext.Current.CancellationToken
            );

    private static void MapGated(IEndpointRouteBuilder endpoints) =>
        endpoints
            .MapGroup("/test/gated")
            .RequireFeature(FeatureFlags.AiAssistant)
            .MapPost("/item", (Body body) => body.Name);

    private sealed record Body(string Name);
}
