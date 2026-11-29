using backend_dotnet.Data;
using backend_dotnet.Services;
using backend_dotnet.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace backend_dotnet.Controllers;

// Ánh xạ lỗi đã biết sang HTTP. Service có thể báo lỗi nghiệp vụ mà không cần biết về MVC.
public sealed class ApiExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var exception = context.Exception is DbUpdateException { InnerException: PostgresException postgres }
            ? postgres
            : context.Exception;

        context.Result = exception switch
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
            PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: HrmDbContext.DepartmentCodeIndex
            } => new BadRequestObjectResult(new { error = "Mã phòng ban đã tồn tại." }),
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: WorkScheduleModel.ActiveScheduleIndex }
                => new ConflictObjectResult(ErrorBody("Nhân viên đã có ca làm việc trong ngày này.")),
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName:
                PayrollModel.TemplateCodeIndex or PayrollModel.PeriodCodeIndex or PayrollModel.TemplateItemCodeIndex or
                PayrollModel.ResultIndex or PayrollModel.ResultItemIndex or PayrollModel.DetailIndex }
                => new ConflictObjectResult(ErrorBody("Mã hoặc liên kết bảng lương đã tồn tại.")),
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName:
                "ux_users_username" or "ux_users_email" or "ux_roles_name" or "ux_user_roles_pair" or
                CatalogModel.PositionCodeIndex or CatalogModel.ConfigCodeIndex or CatalogModel.ConfigKeyIndex or
                PersonnelModel.CertificateCodeIndex or PersonnelModel.UserPersonIndex or
                EmploymentModel.StaffCodeIndex or EmploymentModel.AgreementNumberIndex or "PK_staff" or
                RecruitmentModel.RequestCodeIndex or RecruitmentModel.CandidateCodeIndex or RecruitmentModel.CandidateCvIndex } error
                => new BadRequestObjectResult(ErrorBody(DuplicateMessage(error.ConstraintName))),
            DbUpdateConcurrencyException or
                PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected }
                => new ConflictObjectResult(new { error = "Dữ liệu vừa thay đổi. Vui lòng tải lại và thử lại." }),
            _ => null
        };

        context.ExceptionHandled = context.Result is not null;
    }

    private static object ErrorBody(string message) => new { error = message, message };

    private static string DuplicateMessage(string? constraint) => constraint switch
    {
        "ux_users_username" => "Tên đăng nhập đã tồn tại.",
        "ux_users_email" => "Email đã tồn tại.",
        "ux_roles_name" => "Tên vai trò đã tồn tại.",
        CatalogModel.PositionCodeIndex => "Mã vị trí đã tồn tại.",
        CatalogModel.ConfigCodeIndex => "Mã cấu hình đã tồn tại.",
        CatalogModel.ConfigKeyIndex => "Config key đã tồn tại.",
        PersonnelModel.CertificateCodeIndex => "Mã chứng chỉ đã tồn tại.",
        PersonnelModel.UserPersonIndex => "Hồ sơ đã được liên kết với một tài khoản khác.",
        EmploymentModel.StaffCodeIndex => "Mã nhân viên đã tồn tại.",
        EmploymentModel.AgreementNumberIndex => "Số hợp đồng đã tồn tại.",
        "PK_staff" => "Hồ sơ này đã có bản ghi nhân viên.",
        RecruitmentModel.RequestCodeIndex => "Mã yêu cầu tuyển dụng đã tồn tại.",
        RecruitmentModel.CandidateCodeIndex => "Mã ứng viên đã tồn tại.",
        RecruitmentModel.CandidateCvIndex => "CV đã được gắn với một hồ sơ ứng viên.",
        _ => "Người dùng đã có vai trò này."
    };
}
