using Serilog.Context;

namespace Portal.Host.Observability;

internal sealed class LogContextMiddleware(RequestDelegate next)
{
    // Internal user ID claim, added at sign-in. Never a name or an email address.
    public const string UserIdClaim = "portal_user_id";

    public async Task InvokeAsync(HttpContext context)
    {
        using (LogContext.PushProperty(LogFields.CorrelationId, CorrelationId(context)))
        using (LogContext.PushProperty(LogFields.UserId, UserId(context)))
        {
            await next(context);
        }
    }

    // ASP.NET Core request ID until a correlation header sets it.
    public static string CorrelationId(HttpContext context) => context.TraceIdentifier;

    public static string? UserId(HttpContext context) => context.User.FindFirst(UserIdClaim)?.Value;
}
