namespace Portal.Platform.Features;

public interface IFeatureFlags
{
    Task<bool> IsOnAsync(string flag);
}
