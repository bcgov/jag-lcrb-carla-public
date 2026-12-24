namespace Portal.Platform.Features;

public static class FeatureFlags
{
    public const string AiAssistant = "AiAssistant";

    public static IReadOnlyList<string> All { get; } = [AiAssistant];
}
