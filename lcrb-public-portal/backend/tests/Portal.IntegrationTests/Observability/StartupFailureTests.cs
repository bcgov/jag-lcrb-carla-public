using System.Diagnostics;

namespace Portal.IntegrationTests.Observability;

public class StartupFailureTests
{
    [Fact]
    public async Task Broken_settings_file_writes_a_structured_fatal_line()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(folder, "appsettings.json"),
                "{ broken",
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

            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync(
                TestContext.Current.CancellationToken
            );
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                TestContext.Current.CancellationToken
            );
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            await process.WaitForExitAsync(timeout.Token);

            Assert.NotEqual(0, process.ExitCode);
            var text = await output;
            Assert.Contains("\"@l\":\"Fatal\"", text);
            Assert.Contains("Host stopped unexpectedly", text);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
