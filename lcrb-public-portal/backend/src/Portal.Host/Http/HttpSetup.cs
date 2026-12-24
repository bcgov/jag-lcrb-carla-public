using System.Text.Json.Serialization;

namespace Portal.Host.Http;

internal static class HttpSetup
{
    public static IServiceCollection AddPortalHttp(this IServiceCollection services)
    {
        services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = context =>
            {
                context.ProblemDetails.Extensions.Remove("traceId");
                context.ProblemDetails.Extensions["correlationId"] = context
                    .HttpContext
                    .TraceIdentifier;
            }
        );
        services.AddSingleton<IProblemDetailsWriter, AnyAcceptProblemWriter>();
        // Development throws on invalid JSON by default, which gives a 500.
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        // Numbers sent as text are an error, so the contract gives each number one type.
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict
        );
        return services;
    }

    // Goes before the request log, so the log has the correlation ID and also the exception.
    public static WebApplication UsePortalHttp(this WebApplication app)
    {
        app.Use(
            (context, next) =>
            {
                context.TraceIdentifier = CorrelationId.From(
                    context.Request.Headers[CorrelationId.Header].ToString()
                );
                // The exception handler clears headers, so add them when the response starts.
                context.Response.OnStarting(() =>
                {
                    AddHeaders(context);
                    return Task.CompletedTask;
                });
                return next(context);
            }
        );
        app.UseExceptionHandler(
            // The request log already writes the exception.
            new ExceptionHandlerOptions { SuppressDiagnosticsCallback = _ => true }
        );
        app.UseStatusCodePages();
        return app;
    }

    private static void AddHeaders(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers[CorrelationId.Header] = context.TraceIdentifier;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
        if (headers.CacheControl.Count == 0)
        {
            headers.CacheControl = "no-store";
        }
    }
}
