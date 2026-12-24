using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Portal.IntegrationTests.Endpoints;

public class EndpointRuleTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] ApprovedWithoutVersion =
    [
        "/healthz",
        "/healthz/live",
        "/healthz/ready",
        "/hc/live",
        "/hc/ready",
        "/internal/reference-data/cache/clear",
    ];

    // A new public endpoint goes here only after approval.
    private static readonly string[] ApprovedAnonymous =
    [
        .. ApprovedWithoutVersion,
        "/v1/features",
    ];

    [Fact]
    public void Every_endpoint_has_a_permission_or_is_approved_as_anonymous() =>
        Assert.Empty(WithoutPermission(Endpoints(_ => { })));

    [Fact]
    public void Every_endpoint_path_starts_with_the_version() =>
        Assert.Empty(WithoutVersion(Endpoints(_ => { })));

    [Fact]
    public void The_rules_see_the_host_endpoints() =>
        Assert.Equal(
            ApprovedWithoutVersion.Order(),
            Endpoints(_ => { }).Select(Path).Intersect(ApprovedWithoutVersion).Order()
        );

    [Fact]
    public void The_permission_rule_finds_each_kind_of_mistake()
    {
        var endpoints = Endpoints(app =>
        {
            app.MapGet("/v1/rule/good", () => "").RequireAuthorization("samples.read");
            app.MapGet("/v1/rule/none", () => "");
            app.MapGet("/v1/rule/no-name", () => "").RequireAuthorization();
            app.MapGet("/v1/rule/open", () => "").AllowAnonymous();
            app.MapGet("/v1/rule/both", () => "")
                .RequireAuthorization("samples.read")
                .AllowAnonymous();
        });

        Assert.Equal(
            ["/v1/rule/both", "/v1/rule/no-name", "/v1/rule/none", "/v1/rule/open"],
            WithoutPermission(endpoints).Where(IsSample).Order()
        );
    }

    [Fact]
    public void The_version_rule_finds_a_path_with_no_version()
    {
        var endpoints = Endpoints(app =>
        {
            app.MapGet("/v1/rule/good", () => "");
            app.MapGet("/rule/samples", () => "");
            app.MapGet("/v10/rule/samples", () => "");
        });

        Assert.Equal(
            ["/rule/samples", "/v10/rule/samples"],
            WithoutVersion(endpoints).Where(IsSample).Order()
        );
    }

    private static IEnumerable<string> WithoutPermission(IEnumerable<RouteEndpoint> endpoints) =>
        endpoints
            .Where(endpoint =>
                endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
                || !endpoint
                    .Metadata.GetOrderedMetadata<IAuthorizeData>()
                    .Any(rule => !string.IsNullOrEmpty(rule.Policy))
            )
            .Select(Path)
            .Except(ApprovedAnonymous);

    private static IEnumerable<string> WithoutVersion(IEnumerable<RouteEndpoint> endpoints) =>
        endpoints
            .Select(Path)
            .Where(path => !path.StartsWith("/v1/", StringComparison.Ordinal))
            .Except(ApprovedWithoutVersion);

    // A mistake in a real endpoint must fail only the tests of the real endpoints.
    private static bool IsSample(string path) => path.Contains("/rule/");

    private static string Path(RouteEndpoint endpoint) => endpoint.RoutePattern.RawText ?? "";

    private RouteEndpoint[] Endpoints(Action<IEndpointRouteBuilder> samples)
    {
        var host = factory.WithWebHostBuilder(host =>
            host.UseSetting("MANAGEMENT_PORT", "8081")
                .ConfigureServices(services =>
                    services.AddSingleton<IStartupFilter>(new SampleEndpoints(samples))
                )
        );
        return
        [
            .. host
                .Services.GetRequiredService<EndpointDataSource>()
                .Endpoints.OfType<RouteEndpoint>(),
        ];
    }

    private sealed class SampleEndpoints(Action<IEndpointRouteBuilder> map) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
            app =>
            {
                next(app);
                app.UseRouting();
                app.UseEndpoints(map);
            };
    }
}
