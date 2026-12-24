using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Portal.ContractTests.OpenApi;

public class DocumentTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Document_has_the_title_and_the_version()
    {
        var info = (await Document()).GetProperty("info");

        Assert.Equal("LCRB Portal API", info.GetProperty("title").GetString());
        Assert.Equal("v1", info.GetProperty("version").GetString());
    }

    [Theory]
    [InlineData("/v1/samples/{id}", "get", "samples.read")]
    [InlineData("/v1/samples/{id}", "put", "samples.read, samples.write")]
    [InlineData("/v1/samples/open", "post", "anonymous")]
    public async Task Endpoint_shows_its_permission(string path, string method, string permission)
    {
        var operation = Operation(await Document(), path, method);

        Assert.Equal(permission, operation.GetProperty("x-permission").GetString());
    }

    [Theory]
    [InlineData("/v1/samples/{id}", "get", new[] { "200", "401", "403", "404", "500" })]
    [InlineData("/v1/samples/open", "post", new[] { "204", "400", "500" })]
    public async Task Endpoint_shows_its_responses(string path, string method, string[] expected)
    {
        var responses = Operation(await Document(), path, method).GetProperty("responses");

        Assert.Equal(expected, responses.EnumerateObject().Select(r => r.Name).Order());
        foreach (var error in responses.EnumerateObject().Where(r => r.Name[0] is '4' or '5'))
        {
            Assert.True(
                error
                    .Value.GetProperty("content")
                    .GetProperty("application/problem+json")
                    .GetProperty("schema")
                    .TryGetProperty("$ref", out _)
            );
        }
    }

    [Theory]
    [InlineData("ProblemDetails")]
    [InlineData("HttpValidationProblemDetails")]
    public async Task Errors_show_the_correlation_id(string schema)
    {
        var properties = Schema(await Document(), schema);

        Assert.Equal(
            "string",
            properties.GetProperty("correlationId").GetProperty("type").GetString()
        );
    }

    [Fact]
    public async Task Numbers_have_one_type()
    {
        var properties = Schema(await Document(), "Sample");

        Assert.Equal("integer", properties.GetProperty("count").GetProperty("type").GetString());
    }

    [Fact]
    public async Task Internal_and_health_endpoints_are_not_in_the_document()
    {
        var paths = (await Document()).GetProperty("paths").EnumerateObject();

        Assert.All(paths, path => Assert.StartsWith("/v1/", path.Name));
    }

    private static JsonElement Operation(JsonElement document, string path, string method) =>
        document.GetProperty("paths").GetProperty(path).GetProperty(method);

    private static JsonElement Schema(JsonElement document, string name) =>
        document
            .GetProperty("components")
            .GetProperty("schemas")
            .GetProperty(name)
            .GetProperty("properties");

    private async Task<JsonElement> Document()
    {
        var host = factory.WithWebHostBuilder(host =>
            host.UseSetting("MANAGEMENT_PORT", "8081")
                .ConfigureServices(services =>
                    services.AddSingleton<IStartupFilter>(new SampleEndpoints())
                )
        );
        var json = await Contract.GenerateAsync(
            host.Services,
            TestContext.Current.CancellationToken
        );
        return JsonSerializer.Deserialize<JsonElement>(json);
    }

    private sealed class SampleEndpoints : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
            app =>
            {
                next(app);
                app.UseRouting();
                app.UseEndpoints(endpoints =>
                {
                    var samples = endpoints.MapGroup("/v1/samples");
                    var known = samples.MapGroup("/{id}").RequireAuthorization("samples.read");
                    known
                        .MapGet("", (string id) => TypedResults.Ok(new Sample(id, 1)))
                        .ProducesProblem(StatusCodes.Status404NotFound);
                    known
                        .MapPut("", (string id, Sample sample) => TypedResults.NoContent())
                        .RequireAuthorization("samples.write");
                    samples
                        .MapPost("/open", (Sample sample) => TypedResults.NoContent())
                        .AllowAnonymous()
                        .ProducesValidationProblem();
                });
            };
    }

    private sealed record Sample(string Id, int Count);
}
