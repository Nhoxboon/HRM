using backend_dotnet.Repositories;
using backend_dotnet.Services;
using backend_dotnet.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace backend_dotnet.Controllers;

// Ánh xạ lỗi đã biết sang HTTP. Service có thể báo lỗi nghiệp vụ mà không cần biết về MVC.
public sealed class ApiExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        context.Result = context.Exception switch
        {
            DepartmentNotFoundException error => new NotFoundObjectResult(new { error = error.Message }),
            DepartmentValidationException error => new BadRequestObjectResult(new { error = error.Message }),
            CatalogNotFoundException error => new NotFoundObjectResult(ErrorBody(error.Message)),
            PersonnelValidationException error => new BadRequestObjectResult(ErrorBody(error.Message)),
            WorkScheduleForbiddenException error => new ObjectResult(ErrorBody(error.Message))
                { StatusCode = StatusCodes.Status403Forbidden },
            WorkScheduleConflictException error => new ConflictObjectResult(ErrorBody(error.Message)),
            PayrollConflictException error => new ConflictObjectResult(ErrorBody(error.Message)),
            PayrollMailUnavailableException error => new ObjectResult(ErrorBody(error.Message))
                { StatusCode = StatusCodes.Status503ServiceUnavailable },
            FileInUseException error => new ConflictObjectResult(ErrorBody(error.Message)),
            ObjectStorageException error => new ObjectResult(ErrorBody(error.Message))
                { StatusCode = StatusCodes.Status503ServiceUnavailable },
            AccountException { Error: AccountError.NotFound } error => new NotFoundObjectResult(ErrorBody(error.Message)),
            AccountException { Error: AccountError.Unauthorized } error => new UnauthorizedObjectResult(ErrorBody(error.Message)),
            AccountException error => new BadRequestObjectResult(ErrorBody(error.Message)),
            _ => ToPersistenceResult(context.Exception)
        };

        context.ExceptionHandled = context.Result is not null;
    }

    private static object ErrorBody(string message) => new { error = message, message };

    private static IActionResult? ToPersistenceResult(Exception exception)
    {
        var error = PersistenceErrors.Describe(exception);
        if (error is null) return null;
        var body = error.IncludeMessage ? ErrorBody(error.Message) : new { error = error.Message };
        return error.Kind == PersistenceErrorKind.Conflict
            ? new ConflictObjectResult(body)
            : new BadRequestObjectResult(body);
    }
}
