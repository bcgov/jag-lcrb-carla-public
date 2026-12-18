using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portal.Platform.Data;

namespace Portal.IntegrationTests.Dataverse;

public class CacheEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string ClearPath = "/internal/reference-data/cache/clear";

    [Fact]
    public async Task Clear_returns_204_and_clears_the_cache()
    {
        var cache = new CountingCache();
        var client = factory
            .WithWebHostBuilder(host =>
                host.ConfigureServices(services => services.AddSingleton<IReferenceCache>(cache))
            )
            .CreateClient();

        var response = await client.PostAsync(
            ClearPath,
            null,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(1, cache.Clears);
    }

    [Fact]
    public async Task Clear_accepts_post_only()
    {
        var response = await factory
            .CreateClient()
            .GetAsync(ClearPath, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    private sealed class CountingCache : IReferenceCache
    {
        public int Clears { get; private set; }

        public void Clear() => Clears++;
    }
}
