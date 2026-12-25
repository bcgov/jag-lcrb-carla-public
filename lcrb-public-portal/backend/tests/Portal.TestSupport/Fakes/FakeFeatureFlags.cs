using Portal.Platform.Features;

namespace Portal.TestSupport.Fakes;

// Every flag is off until the test turns it on.
public sealed class FakeFeatureFlags : IFeatureFlags
{
    private readonly HashSet<string> on = [];

    public void TurnOn(string flag) => on.Add(flag);

    public Task<bool> IsOnAsync(string flag) => Task.FromResult(on.Contains(flag));
}
