using Serilog;
using Serilog.Configuration;
using Serilog.Debugging;
using Serilog.Events;
using Serilog.Formatting.Compact;
using Serilog.Sinks.Splunk;

namespace Portal.Host.Observability;

internal static class ObservabilityExtensions
{
    private const string TextTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}";

    public static WebApplicationBuilder AddPortalObservability(this WebApplicationBuilder builder)
    {
        var isDevelopment = builder.Environment.IsDevelopment();
        var splunk = SplunkSettings.From(builder.Configuration);
        if (splunk is not null)
        {
            ReportSinkErrors(Console.Error);
        }

        builder.Services.AddSerilog(
            (services, logger) =>
            {
                logger
                    .ReadFrom.Configuration(builder.Configuration)
                    .ReadFrom.Services(services)
                    .Enrich.FromLogContext()
                    .Enrich.With<RawPathRemover>();
                WriteToConsole(logger.WriteTo, isDevelopment);
                if (splunk is not null)
                {
                    WriteToSplunk(logger.WriteTo, splunk);
                }
            },
            preserveStaticLogger: true
        );
        return builder;
    }

    public static WebApplication UsePortalObservability(this WebApplication app)
    {
        app.UseSerilogRequestLogging(options =>
        {
            options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
            options.MessageTemplate =
                "HTTP {RequestMethod} {Endpoint} responded {StatusCode} in {ElapsedMs:0.0} ms";
            options.GetMessageTemplateProperties = (context, _, elapsedMs, statusCode) =>
                [
                    new LogEventProperty("RequestMethod", new ScalarValue(context.Request.Method)),
                    new LogEventProperty(LogFields.Endpoint, new ScalarValue(EndpointOf(context))),
                    new LogEventProperty("StatusCode", new ScalarValue(statusCode)),
                    new LogEventProperty(LogFields.ElapsedMs, new ScalarValue(elapsedMs)),
                ];
            options.GetLevel = Level;
            options.EnrichDiagnosticContext = (diagnostics, context) =>
            {
                diagnostics.Set(
                    LogFields.CorrelationId,
                    LogContextMiddleware.CorrelationId(context)
                );
                diagnostics.Set(LogFields.UserId, LogContextMiddleware.UserId(context));
            };
        });
        app.UseMiddleware<LogContextMiddleware>();
        return app;
    }

    // Writes startup failures in the same format before the app logger exists.
    public static Serilog.Core.Logger CreateStartupLogger(bool isDevelopment)
    {
        var logger = new LoggerConfiguration();
        WriteToConsole(logger.WriteTo, isDevelopment);
        return logger.CreateLogger();
    }

    // Route pattern only, so IDs and query values in the real path never reach the logs.
    internal static string? EndpointOf(HttpContext context) =>
        (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;

    internal static LogEventLevel Level(HttpContext context, double elapsedMs, Exception? error)
    {
        if (error is not null || context.Response.StatusCode >= 500)
        {
            return LogEventLevel.Error;
        }

        var path = context.Request.Path;
        return path.StartsWithSegments("/healthz") || path.StartsWithSegments("/hc")
            ? LogEventLevel.Debug
            : LogEventLevel.Information;
    }

    private static void WriteToConsole(LoggerSinkConfiguration writeTo, bool isDevelopment)
    {
        if (isDevelopment)
        {
            writeTo.Console(outputTemplate: TextTemplate);
        }
        else
        {
            writeTo.Console(new RenderedCompactJsonFormatter());
        }
    }

    // Splunk delivery errors go only to the Serilog self log, so send it to stderr for the pod logs.
    internal static void ReportSinkErrors(TextWriter writer) =>
        SelfLog.Enable(TextWriter.Synchronized(writer));

    internal static void WriteToSplunk(LoggerSinkConfiguration writeTo, SplunkSettings splunk)
    {
        if (splunk.Channel is null)
        {
            writeTo.EventCollector(splunk.CollectorUrl, splunk.Token);
            return;
        }

        var fields = new CustomFields();
        fields.CustomFieldList.Add(new CustomField("channel", splunk.Channel));
        writeTo.EventCollector(splunk.CollectorUrl, splunk.Token, fields);
    }
}
