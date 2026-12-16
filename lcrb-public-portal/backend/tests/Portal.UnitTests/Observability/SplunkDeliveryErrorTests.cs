using System.Net;
using System.Net.Sockets;
using System.Text;
using Portal.Host.Observability;
using Serilog;
using Serilog.Debugging;

namespace Portal.UnitTests.Observability;

public class SplunkDeliveryErrorTests
{
    [Fact]
    public async Task Rejected_delivery_is_reported_to_the_error_writer()
    {
        using var collector = new TcpListener(IPAddress.Loopback, 0);
        collector.Start();
        _ = RejectAll(collector);
        var url = $"http://127.0.0.1:{((IPEndPoint)collector.LocalEndpoint).Port}";
        var errors = new StringWriter();
        ObservabilityExtensions.ReportSinkErrors(errors);
        try
        {
            var configuration = new LoggerConfiguration();
            ObservabilityExtensions.WriteToSplunk(
                configuration.WriteTo,
                new SplunkSettings(url, "token", null)
            );
            using (var logger = configuration.CreateLogger())
            {
                logger.Information("delivery check");
            }

            Assert.Contains("Forbidden", errors.ToString());
        }
        finally
        {
            SelfLog.Disable();
        }
    }

    private static async Task RejectAll(TcpListener collector)
    {
        var reply = Encoding.ASCII.GetBytes(
            "HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"
        );
        try
        {
            while (true)
            {
                using var client = await collector.AcceptTcpClientAsync();
                var stream = client.GetStream();
                if (await stream.ReadAsync(new byte[8192]) > 0)
                {
                    await stream.WriteAsync(reply);
                }
            }
        }
        catch (ObjectDisposedException) { }
        catch (SocketException) { }
    }
}
