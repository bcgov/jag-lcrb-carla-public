using Portal.Platform.Data;

namespace Portal.TestSupport.Fakes;

public sealed class FakeReferenceCache : IReferenceCache
{
    public int Clears { get; private set; }

    public void Clear() => Clears++;
}
