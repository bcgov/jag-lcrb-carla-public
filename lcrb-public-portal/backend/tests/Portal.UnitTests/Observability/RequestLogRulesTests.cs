using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Portal.Host.Observability;
using Serilog.Events;

namespace Portal.UnitTests.Observability;

public class RequestLogRulesTests
{
    [Fact]
    public void Endpoint_is_the_route_pattern_not_the_real_path()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/licences/12345";
        context.SetEndpoint(
            new RouteEndpoint(
                _ => Task.CompletedTask,
                RoutePatternFactory.Parse("/api/licences/{id}"),
                0,
                EndpointMetadataCollection.Empty,
                null
            )
        );

        Assert.Equal("/api/licences/{id}", ObservabilityExtensions.EndpointOf(context));
    }

    [Fact]
    public void Endpoint_is_empty_when_no_route_matched() =>
        Assert.Null(ObservabilityExtensions.EndpointOf(new DefaultHttpContext()));

    [Theory]
    [InlineData("/healthz", 200, LogEventLevel.Debug)]
    [InlineData("/healthz/live", 200, LogEventLevel.Debug)]
    [InlineData("/hc/ready", 200, LogEventLevel.Debug)]
    [InlineData("/healthz/ready", 503, LogEventLevel.Error)]
    [InlineData("/api/licences", 200, LogEventLevel.Information)]
    [InlineData("/api/licences", 404, LogEventLevel.Information)]
    [InlineData("/api/licences", 500, LogEventLevel.Error)]
    public void Level_follows_path_and_status(string path, int status, LogEventLevel expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Response.StatusCode = status;

        Assert.Equal(expected, ObservabilityExtensions.Level(context, 1, null));
    }

    [Fact]
    public void Level_is_error_on_exception()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/healthz";

        Assert.Equal(
            LogEventLevel.Error,
            ObservabilityExtensions.Level(context, 1, new InvalidOperationException())
        );
    }

    [Fact]
    public void User_id_comes_from_the_internal_claim_only()
    {
        var context = new DefaultHttpContext();
        Assert.Null(LogContextMiddleware.UserId(context));

        context.User = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity([
                new(LogContextMiddleware.UserIdClaim, "user-42"),
                new(System.Security.Claims.ClaimTypes.Email, "person@example.com"),
            ])
        );
        Assert.Equal("user-42", LogContextMiddleware.UserId(context));
    }
}
