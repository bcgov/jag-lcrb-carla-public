using Portal.Integrations.Dataverse;

namespace Portal.UnitTests.Dataverse;

public class DataverseConnectionTests
{
    [Fact]
    public void Failed_start_is_tried_again_after_the_reconnect_interval_only()
    {
        var time = new ManualTime();
        var attempts = 0;
        var service = new FakeOrganizationService();
        var connection = new DataverseConnection(
            () => ++attempts == 1 ? throw new TimeoutException() : service,
            time
        );

        Assert.Throws<TimeoutException>(() => connection.Service);
        time.Now += DataverseConnection.ReconnectInterval / 2;
        Assert.Throws<TimeoutException>(() => connection.Service);
        Assert.Equal(1, attempts);

        time.Now += DataverseConnection.ReconnectInterval;
        Assert.Same(service, connection.Service);
        Assert.Same(service, connection.Service);
        Assert.Equal(2, attempts);
    }
}
