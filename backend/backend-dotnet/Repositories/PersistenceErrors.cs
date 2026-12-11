using backend_dotnet.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace backend_dotnet.Repositories;

internal enum PersistenceErrorKind
{
    Validation,
    Conflict
}

internal sealed record PersistenceError(PersistenceErrorKind Kind, string Message, bool IncludeMessage = true);

internal static class PersistenceErrors
{
    public static bool IsWriteFailure(Exception error) => error is DbUpdateException;

    public static PersistenceError? Describe(Exception error)
    {
        var cause = error is DbUpdateException { InnerException: PostgresException postgres } ? postgres : error;
        return cause switch
        {
            PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: HrmDbContext.DepartmentCodeIndex
            } => new(PersistenceErrorKind.Validation, "Mã phòng ban đã tồn tại.", IncludeMessage: false),
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: WorkScheduleModel.ActiveScheduleIndex }
                => new(PersistenceErrorKind.Conflict, "Nhân viên đã có ca làm việc trong ngày này."),
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName:
                PayrollModel.TemplateCodeIndex or PayrollModel.PeriodCodeIndex or PayrollModel.TemplateItemCodeIndex or
                PayrollModel.ResultIndex or PayrollModel.ResultItemIndex or PayrollModel.DetailIndex }
                => new(PersistenceErrorKind.Conflict, "Mã hoặc liên kết bảng lương đã tồn tại."),
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName:
                "ux_users_username" or "ux_users_email" or "ux_roles_name" or "ux_user_roles_pair" or
                CatalogModel.PositionCodeIndex or CatalogModel.ConfigCodeIndex or CatalogModel.ConfigKeyIndex or
                PersonnelModel.CertificateCodeIndex or PersonnelModel.UserPersonIndex or
                EmploymentModel.StaffCodeIndex or EmploymentModel.AgreementNumberIndex or "PK_staff" or
                RecruitmentModel.RequestCodeIndex or RecruitmentModel.CandidateCodeIndex or RecruitmentModel.CandidateCvIndex } duplicate
                => new(PersistenceErrorKind.Validation, DuplicateMessage(duplicate.ConstraintName)),
            DbUpdateConcurrencyException or
                PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected }
                => new(PersistenceErrorKind.Conflict, "Dữ liệu vừa thay đổi. Vui lòng tải lại và thử lại.", IncludeMessage: false),
            _ => null
        };
    }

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
