using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Portal.SharedKernel;

namespace Portal.Platform.Http;

public static class ErrorResponses
{
    public static ProblemHttpResult ToProblem(this Error error) =>
        error.Kind switch
        {
            ErrorKind.Validation => TypedResults.Problem(
                new HttpValidationProblemDetails(error.Fields.ToDictionary())
                {
                    Status = StatusCodes.Status400BadRequest,
                    Detail = error.Message,
                }
            ),
            ErrorKind.Forbidden => Problem(error, StatusCodes.Status403Forbidden),
            ErrorKind.NotFound => Problem(error, StatusCodes.Status404NotFound),
            ErrorKind.Conflict => Problem(error, StatusCodes.Status409Conflict),
            _ => throw new ArgumentOutOfRangeException(nameof(error)),
        };

    private static ProblemHttpResult Problem(Error error, int status) =>
        TypedResults.Problem(error.Message, statusCode: status);
}
