using backend_dotnet.Contracts;
using backend_dotnet.Entities;

namespace backend_dotnet.Services;

internal static class PayrollRules
{
    public const string BasicSalary = "LUONG_CO_BAN";
    public const string ActualDays = "SO_NGAY_CONG_THUC_TE";
    public const string StandardDays = "SO_NGAY_CONG_TIEU_CHUAN";

    private static readonly string[] TotalCodes =
        ["THUC_LINH", "NET_SALARY", "NET", "TONG_THU_NHAP", "TONG_LUONG", "TOTAL_SALARY", "TOTAL"];

    public static bool IsSystemCode(string code) => code is BasicSalary or ActualDays or StandardDays;
    public static bool IsDayCount(string code) => code is ActualDays or StandardDays;

    public static void Void(IPayrollRecord item)
    {
        item.Voided = true;
        item.UpdatedAt = DateTimeOffset.UtcNow;
    }

    public static Guid RequiredId(Guid? id, IdReference? reference, string field)
    {
        if (id.HasValue && reference is not null && id != reference.Id)
            throw new PersonnelValidationException($"ID {field} không khớp.");
        var chosen = id ?? reference?.Id;
        return chosen is Guid value && value != Guid.Empty ? value
            : throw new PersonnelValidationException($"Cần chọn {field}.");
    }

    public static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static decimal RoundValue(decimal value)
    {
        var rounded = decimal.Round(value, 2, MidpointRounding.AwayFromZero);
        if (rounded is < -99999999999999999.99m or > 99999999999999999.99m)
            throw new PersonnelValidationException("Giá trị khoản lương vượt giới hạn lưu trữ.");
        return rounded;
    }

    public static TLine? TotalLine<TLine>(IEnumerable<TLine> orderedLines, Func<TLine, string> code)
        where TLine : class
    {
        var lines = orderedLines.ToArray();
        foreach (var totalCode in TotalCodes)
        {
            if (lines.FirstOrDefault(line => code(line) == totalCode) is { } total) return total;
        }
        return lines.LastOrDefault();
    }

    public static IEnumerable<SalaryResultItemDetail> OrderedLines(SalaryResultItem item) =>
        item.Details.Where(detail => !detail.Voided).OrderBy(detail => detail.DisplayOrder)
            .ThenBy(detail => detail.Code, StringComparer.Ordinal).ThenBy(detail => detail.SalaryTemplateItemId);

    public static void SetLine(SalaryResultItemDetail detail, SalaryTemplateItem template, decimal value)
    {
        detail.SalaryTemplateItemId = template.Id;
        detail.Code = template.Code;
        detail.Name = template.Name;
        detail.DisplayOrder = template.DisplayOrder;
        detail.SalaryItemType = template.SalaryItemType;
        detail.Value = value;
        detail.UpdatedAt = DateTimeOffset.UtcNow;
    }
}

public sealed class PayrollConflictException(string message) : Exception(message);
public sealed class PayrollMailUnavailableException() : Exception("Chưa cấu hình dịch vụ gửi email bảng lương.");
