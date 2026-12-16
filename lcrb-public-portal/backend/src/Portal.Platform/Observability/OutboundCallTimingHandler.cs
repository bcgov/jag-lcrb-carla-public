using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Portal.Platform.Observability;

// Times each outbound call; logs the host only, never the path, query or body.
public sealed class OutboundCallTimingHandler(
    string dependency,
    ILogger<OutboundCallTimingHandler> logger
) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var start = Stopwatch.GetTimestamp();
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            logger.LogInformation(
                "Outbound {Dependency} {Method} {Host} responded {StatusCode} in {ElapsedMs:0.0} ms",
                dependency,
                request.Method.Method,
                request.RequestUri?.Host,
                (int)response.StatusCode,
                Stopwatch.GetElapsedTime(start).TotalMilliseconds
            );
            return response;
        }
        catch (Exception error)
        {
            logger.LogWarning(
                "Outbound {Dependency} {Method} {Host} failed with {ErrorType} in {ElapsedMs:0.0} ms",
                dependency,
                request.Method.Method,
                request.RequestUri?.Host,
                error.GetType().Name,
                Stopwatch.GetElapsedTime(start).TotalMilliseconds
            );
            throw;
        }
    }
}
