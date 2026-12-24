using Microsoft.AspNetCore.Mvc.Testing;

namespace Portal.ContractTests.OpenApi;

public class PublishedContractTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    // With UPDATE_CONTRACT=true this writes the file. Only the Make target sets it.
    [Fact]
    public async Task Saved_contract_matches_the_code()
    {
        var token = TestContext.Current.CancellationToken;
        var current = await Contract.GenerateAsync(factory.Services, token);

        if (Environment.GetEnvironmentVariable("UPDATE_CONTRACT") == "true")
        {
            await File.WriteAllTextAsync(Contract.FilePath, current, token);
            return;
        }

        var saved = File.Exists(Contract.FilePath)
            ? await File.ReadAllTextAsync(Contract.FilePath, token)
            : "";
        Assert.True(
            saved == current,
            "The API changed, but contracts/portal-api-v1.json did not. "
                + "Run `make public-be-contract` and save the file with your change."
        );
    }
}
