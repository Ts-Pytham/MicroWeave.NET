using Microsoft.AspNetCore.Http;
using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Http;

internal static class ApiErrors
{
    public static IResult ToProblem(this Error error)
    {
        var statusCode = error.Kind switch
        {
            ErrorKind.Validation => StatusCodes.Status400BadRequest,
            ErrorKind.RuleViolation => StatusCodes.Status422UnprocessableEntity,
            ErrorKind.NotFound => StatusCodes.Status404NotFound,
            ErrorKind.Conflict => StatusCodes.Status409Conflict,
            _ => throw new InvalidOperationException("The application returned an unsupported error kind.")
        };

        return Results.Problem(
            detail: error.Message,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}
