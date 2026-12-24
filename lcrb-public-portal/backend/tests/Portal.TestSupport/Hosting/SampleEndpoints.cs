using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;

namespace Portal.TestSupport.Hosting;

// Adds endpoints for one test. The route is matched before the host pipeline, so the host's own checks apply.
public sealed class SampleEndpoints(Action<IEndpointRouteBuilder> map) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            app.UseRouting();
            next(app);
            app.UseEndpoints(map);
        };
}
