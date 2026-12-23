using Portal.Platform.Http;
using Portal.SharedKernel;

namespace Portal.UnitTests.Http;

public class ErrorTests
{
    [Fact]
    public void Each_kind_has_its_status()
    {
        Assert.Equal(
            400,
            Error.Validation(new Dictionary<string, string[]>()).ToProblem().StatusCode
        );
        Assert.Equal(403, Error.Forbidden("No access.").ToProblem().StatusCode);
        Assert.Equal(404, Error.NotFound("No licence.").ToProblem().StatusCode);
        Assert.Equal(409, Error.Conflict("Already submitted.").ToProblem().StatusCode);
    }

    [Fact]
    public void Message_is_the_detail() =>
        Assert.Equal(
            "No licence.",
            Error.NotFound("No licence.").ToProblem().ProblemDetails.Detail
        );

    [Fact]
    public void Result_holds_a_value_or_an_error()
    {
        Result<int> failed = Error.NotFound("No licence.");
        Result failedCommand = Error.Conflict("Already submitted.");

        Assert.Equal(7, Result<int>.Success(7).Value);
        Assert.True(Result<int>.Success(7).IsSuccess);
        Assert.False(failed.IsSuccess);
        Assert.Equal(ErrorKind.NotFound, failed.Error.Kind);
        Assert.True(Result.Success().IsSuccess);
        Assert.Equal(ErrorKind.Conflict, failedCommand.Error?.Kind);
    }
}
