using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Portal.Host.Configuration;

namespace Portal.UnitTests.Configuration;

public sealed class TierSettingsTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory().FullName;

    public TierSettingsTests()
    {
        File.WriteAllText(Path.Combine(folder, "appsettings.json"), """{"Level":"Information"}""");
        File.WriteAllText(Path.Combine(folder, "appsettings.Test.json"), """{"Level":"Debug"}""");
    }

    [Fact]
    public void Tier_file_overrides_appsettings() =>
        Assert.Equal("Debug", Load(tier: "Test", variable: null)["Level"]);

    [Fact]
    public void Environment_variable_still_wins_over_tier_file() =>
        Assert.Equal("Warning", Load(tier: "Test", variable: "Warning")["Level"]);

    [Fact]
    public void No_tier_keeps_appsettings() =>
        Assert.Equal("Information", Load(tier: null, variable: null)["Level"]);

    [Fact]
    public void Missing_tier_file_is_ignored() =>
        Assert.Equal("Information", Load(tier: "Production", variable: null)["Level"]);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private ConfigurationManager Load(string? tier, string? variable)
    {
        var files = new PhysicalFileProvider(folder);
        var configuration = new ConfigurationManager();
        configuration.AddJsonFile(
            files,
            "appsettings.json",
            optional: false,
            reloadOnChange: false
        );
        configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["DEPLOYMENT_TIER"] = tier,
                ["Level"] = variable,
            }.Where(pair => pair.Value is not null)
        );
        configuration.AddTierSettings(files);
        return configuration;
    }
}
