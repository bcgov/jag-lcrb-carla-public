using System;
using System.Net.Http;
using System.Reflection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Debugging;
using Serilog.Events;
using Serilog.Exceptions;
using Serilog.Sinks.Splunk;

namespace Gov.Lclb.Cllb.Services.FileManager
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var host = CreateHostBuilder(args).Build();
            Log.Logger.Information("File Manager Service Container Started");
            host.Run();
        }

        private static HttpClientHandler CreateSplunkMessageHandler(bool isDevelopment)
        {
            var handler = new HttpClientHandler();

            // Certificate validation is only bypassed in Development (e.g. self-signed local collectors).
            // Elsewhere the collector's certificate must be trusted by the host.
            if (isDevelopment)
            {
                handler.ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true;
            }

            return handler;
        }

        public static IHostBuilder CreateHostBuilder(string[] args)
        {
            return Host
                .CreateDefaultBuilder(args)
                .ConfigureAppConfiguration(
                    (hostingContext, config) =>
                    {
                        config.AddUserSecrets(Assembly.GetExecutingAssembly());
                        config.AddEnvironmentVariables();
                    }
                )
                .ConfigureLogging(
                    (hostingContext, logging) =>
                    {
                        logging.ClearProviders();
                        logging.SetMinimumLevel(LogLevel.Debug);
                        logging.AddDebug();
                        logging.AddEventSourceLogger();
                    }
                )
                .UseSerilog(
                    (hostingContext, loggerConfiguration) =>
                    {
                        // Configured at host build time (not in Startup.Configure) so that startup logs such as
                        // "Now listening on..." are written.
                        var configuration = hostingContext.Configuration;
                        loggerConfiguration.Enrich.FromLogContext().Enrich.WithExceptionDetails();

                        if (
                            !string.IsNullOrEmpty(configuration["SPLUNK_COLLECTOR_URL"])
                            && !string.IsNullOrEmpty(configuration["SPLUNK_TOKEN"])
                        )
                        {
                            loggerConfiguration
                                .WriteTo.Console()
                                .WriteTo.EventCollector(
                                    configuration["SPLUNK_COLLECTOR_URL"],
                                    sourceType: "filemanagerservice",
                                    eventCollectorToken: configuration["SPLUNK_TOKEN"],
                                    restrictedToMinimumLevel: LogEventLevel.Information,
#pragma warning disable CA2000 // Dispose objects before losing scope
                                    messageHandler: CreateSplunkMessageHandler(
                                        hostingContext.HostingEnvironment.IsDevelopment()
                                    )
#pragma warning restore CA2000 // Dispose objects before losing scope
                                );

                            SelfLog.Enable(Console.Error);
                        }
                        else
                        {
                            loggerConfiguration
                                .MinimumLevel.Is(
                                    hostingContext.HostingEnvironment.IsDevelopment()
                                        ? LogEventLevel.Debug
                                        : LogEventLevel.Information
                                )
                                .WriteTo.Console();
                        }
                    }
                )
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder
                        .UseOpenShiftIntegration(_ => _.CertificateMountPoint = "/var/run/secrets/service-cert")
                        .UseStartup<Startup>()
                        .UseKestrel(options =>
                        {
                            options.Limits.MaxRequestBodySize = 512 * 1024 * 1024; // allow large transfers
                            // for macOS local dev but don't have env
                            // options.ListenLocalhost(5001, o => {
                            //     o.Protocols = HttpProtocols.Http2;
                            // });
                        });
                });
        }
    }
}
