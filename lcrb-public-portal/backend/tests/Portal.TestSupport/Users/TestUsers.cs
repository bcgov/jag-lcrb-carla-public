namespace Portal.TestSupport.Users;

public sealed record TestUser(string Id, string Role);

public static class TestUsers
{
    public static readonly TestUser Licensee = new("test-licensee", "Licensee");
    public static readonly TestUser SepApplicant = new("test-sep-applicant", "SepApplicant");
    public static readonly TestUser Police = new("test-police", "Police");
    public static readonly TestUser LocalGovernment = new(
        "test-local-government",
        "LocalGovernment"
    );
    public static readonly TestUser LcrbStaff = new("test-lcrb-staff", "LcrbStaff");

    public static IReadOnlyList<TestUser> All { get; } =
    [Licensee, SepApplicant, Police, LocalGovernment, LcrbStaff];
}
