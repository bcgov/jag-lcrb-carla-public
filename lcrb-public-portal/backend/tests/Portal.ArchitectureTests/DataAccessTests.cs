using NetArchTest.Rules;
using Portal.Platform.Data;

namespace Portal.ArchitectureTests;

public class DataAccessTests
{
    private const string DataverseIntegration = "Portal.Integrations.Dataverse";

    public static TheoryData<string> DataverseFree =>
        [
            .. Backend.Modules,
            .. Backend.Integrations.Where(name => name != DataverseIntegration),
            Backend.Platform,
            Backend.SharedKernel,
            Backend.Host,
        ];

    [Theory]
    [MemberData(nameof(DataverseFree))]
    public void Only_the_dataverse_integration_uses_dataverse_types(string project)
    {
        var result = Types
            .InAssembly(Backend.Load(project))
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.PowerPlatform", "Microsoft.Xrm")
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"Failing types: {string.Join(", ", result.FailingTypeNames ?? [])}"
        );
    }

    [Fact]
    public void No_code_reads_all_columns()
    {
        var offenders = Directory
            .EnumerateFiles(Backend.Src, "*.cs", SearchOption.AllDirectories)
            .Where(path =>
                !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
            )
            .Where(path =>
            {
                var text = File.ReadAllText(path).Replace(" ", "");
                return text.Contains("ColumnSet(true)") || text.Contains("AllColumns");
            })
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Dataverse_client_comes_from_the_shared_library() =>
        Assert.DoesNotContain(
            Directory.EnumerateFiles(Backend.Src, "*.cs", SearchOption.AllDirectories),
            path => File.ReadAllText(path).Contains("new ServiceClient(")
        );

    [Fact]
    public void Every_record_store_call_is_async() =>
        Assert.All(typeof(IRecordStore).GetMethods(), method =>
            Assert.True(typeof(Task).IsAssignableFrom(method.ReturnType), method.Name)
        );
}
