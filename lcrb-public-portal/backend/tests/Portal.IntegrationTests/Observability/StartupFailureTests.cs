using System.Diagnostics;

namespace Portal.IntegrationTests.Observability;

public class StartupFailureTests
{
    private const string Secret = "sample-secret-value";

    [Fact]
    public async Task Broken_settings_file_writes_a_structured_fatal_line() =>
        AssertFatal(await Start("{ broken", []));

    [Fact]
    public async Task Missing_dataverse_setting_stops_a_deployed_backend()
    {
        var output = await Start(
            "{}",
            new()
            {
                ["DEPLOYMENT_TIER"] = "Test",
                ["DYNAMICS_NATIVE_ODATA_URI"] = "https://org.example",
                ["DYNAMICS_AAD_TENANT_ID"] = "",
                ["DYNAMICS_APP_REG_CLIENT_ID"] = "client",
                ["DYNAMICS_APP_REG_CLIENT_KEY"] = Secret,
            }
        );

        AssertFatal(output);
        Assert.Contains("Missing required settings: DYNAMICS_AAD_TENANT_ID", output);
    }

    [Fact]
    public async Task Splunk_token_without_url_stops_the_backend()
    {
        var output = await Start(
            "{}",
            new() { ["SPLUNK_COLLECTOR_URL"] = "", ["SPLUNK_TOKEN"] = Secret }
        );

        AssertFatal(output);
        Assert.Contains("SPLUNK_COLLECTOR_URL and SPLUNK_TOKEN must both be set", output);
    }

    [Fact]
    public async Task Wrong_flag_value_stops_the_backend()
    {
        var output = await Start("{}", new() { ["FeatureManagement__AiAssistant"] = Secret });

        AssertFatal(output);
        Assert.Contains("FeatureManagement__AiAssistant must be true or false", output);
    }

    private static void AssertFatal(string output)
    {
        Assert.Contains("\"@l\":\"Fatal\"", output);
        Assert.Contains("Host stopped unexpectedly", output);
        Assert.DoesNotContain(Secret, output);
    }

    // Runs the real process until it stops, and returns everything it wrote.
    private static async Task<string> Start(string settings, Dictionary<string, string> variables)
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(folder, "appsettings.json"),
                settings,
                TestContext.Current.CancellationToken
            );
            var start = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = folder,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Portal.Host.dll"));
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
            start.Environment["ASPNETCORE_URLS"] = "http://127.0.0.1:0";
            foreach (var (name, value) in variables)
            {
                start.Environment[name] = value;
            }

            using var process = Process.Start(start)!;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                TestContext.Current.CancellationToken
            );
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            try
            {
                var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
                var errors = process.StandardError.ReadToEndAsync(timeout.Token);
                await process.WaitForExitAsync(timeout.Token);

                Assert.NotEqual(0, process.ExitCode);
                return await output + await errors;
            }
            finally
            {
                // A backend that starts by mistake must not stay after the test.
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
