using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TeamTasks.Api.Domain;

namespace TeamTasks.Api.Http;

/// <summary>Bütün hataları tek yerde, aynı biçimde (ProblemDetails) cevaba çevirir.</summary>
public class AppExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<AppExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var problem = new ProblemDetails();

        if (exception is AppException appException)
        {
            problem.Status = ToStatusCode(appException.Kind);
            problem.Detail = appException.Message;
            problem.Extensions["code"] = appException.Code;
        }
        else
        {
            logger.LogError(exception, "Beklenmeyen hata: {Method} {Path}",
                context.Request.Method, context.Request.Path);
            problem.Status = StatusCodes.Status500InternalServerError;
        }

        context.Response.StatusCode = problem.Status.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem
        });
    }

    private static int ToStatusCode(ErrorKind kind) => kind switch
    {
        ErrorKind.Invalid => StatusCodes.Status400BadRequest,
        ErrorKind.Unauthenticated => StatusCodes.Status401Unauthorized,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError
    };
}
