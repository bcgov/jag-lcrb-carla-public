using System.Reflection;
using Portal.Platform.Data;
using Portal.TestSupport.Fakes;

namespace Portal.ArchitectureTests;

public class FakeTests
{
    [Fact]
    public void Every_platform_port_has_a_shared_fake()
    {
        var ports = PortsIn(typeof(IRecordStore).Assembly);
        var missing = WithoutFake(ports);

        Assert.Contains(typeof(IRecordStore), ports);
        Assert.True(
            missing.Count == 0,
            $"Add a fake to Portal.TestSupport/Fakes for: {string.Join(", ", missing)}"
        );
    }

    [Fact]
    public void The_rule_finds_a_port_with_no_fake() =>
        Assert.Equal(["INoFake"], WithoutFake([typeof(IRecordStore), typeof(INoFake)]));

    private static List<Type> PortsIn(Assembly assembly) =>
        [.. assembly.GetExportedTypes().Where(type => type.IsInterface)];

    private static List<string> WithoutFake(IEnumerable<Type> ports)
    {
        var fakes = typeof(FakeRecordStore).Assembly.GetExportedTypes();
        return
        [
            .. ports
                .Where(port => !fakes.Any(fake => fake.IsClass && port.IsAssignableFrom(fake)))
                .Select(port => port.Name),
        ];
    }

    private interface INoFake;
}
