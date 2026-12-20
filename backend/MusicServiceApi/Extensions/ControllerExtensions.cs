using MusicServiceApi.Services;
using MusicServiceApi.Enums;
using Microsoft.AspNetCore.Mvc;

namespace MusicServiceApi.Extensions;

public static class ControllerExtensions
{
    // public static ActionResult FromServiceResult(
    //     this ControllerBase controller,
    //     ServiceResult serviceResult
    // )
    // {
    //     if (serviceResult.IsSuccess)
    //         return new NoContentResult();

    //     return controller.FromServiceFailure(serviceResult);
    // }

    // public static ActionResult FromServiceResult<T>(
    //     this ControllerBase controller,
    //     ServiceResult<T> serviceResult
    // )
    // {
    //     if (serviceResult.IsSuccess)
    //         return new OkObjectResult(serviceResult.Data);

    //     return controller.FromServiceFailure(serviceResult);
    // }

    public static ActionResult FromServiceFailure(this ControllerBase controller, ServiceResult serviceResult)
    {
        if (serviceResult.IsSuccess)
        {
            throw new InvalidOperationException(
                "Cannot create a failure response from a successful ServiceResult."
            );
        }

        var (statusCode, title) = serviceResult.ErrorCode switch
        {
            ErrorType.BadRequest => (StatusCodes.Status400BadRequest, "BadRequest"),
            ErrorType.Unauthorized => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            ErrorType.Forbidden => (StatusCodes.Status403Forbidden, "Forbidden"),
            ErrorType.NotFound => (StatusCodes.Status404NotFound, "Not Found"),
            ErrorType.Conflict => (StatusCodes.Status409Conflict, "Conflict"),
            ErrorType.Validation => (StatusCodes.Status422UnprocessableEntity, "Validation Error"),
            ErrorType.Internal => (StatusCodes.Status500InternalServerError, "Interal Server Error"),
            _ => throw new InvalidOperationException(
                $"Unhandled service error code '{serviceResult.ErrorCode}'"
            ) // handled by global exception handler
        };

        return controller.Problem(
            title: title,
            detail: serviceResult.ErrorMsg,
            statusCode: statusCode
        );
    }
}
