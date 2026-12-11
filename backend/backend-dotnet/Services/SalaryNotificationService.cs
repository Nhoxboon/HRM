using System.Globalization;
using System.Text;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Messaging;
using backend_dotnet.Repositories;
using Microsoft.Extensions.Options;
using MimeKit;

namespace backend_dotnet.Services;

public sealed class SalaryNotificationService(SalaryNotificationRepository repository, HrmUnitOfWork unitOfWork,
    IOptions<SalaryMailOptions> mail, TimeProvider time)
{
    private static readonly CultureInfo Vietnam = CultureInfo.GetCultureInfo("vi-VN");

    public async Task<int> QueueAsync(SendSalaryEmailRequest request, CancellationToken token)
    {
        var periodId = PayrollRules.RequiredId(request.SalaryPeriodId, null, "kỳ lương");
        if (request.IsAllStaff == request.StaffId.HasValue)
            throw new PersonnelValidationException("Chọn một nhân viên hoặc chọn gửi cho tất cả.");
        if (!mail.Value.Enabled) throw new PayrollMailUnavailableException();

        var period = await repository.GetPeriodAsync(periodId, token);
        var results = await repository.ListResultsAsync(period.Id, request.StaffId, token);

        var queued = 0;
        var now = time.GetUtcNow();
        var month = period.StartDate.ToString("MM/yyyy", CultureInfo.InvariantCulture);
        foreach (var group in results.GroupBy(item => item.StaffId))
        {
            var staff = group.First().Staff.Person;
            if (string.IsNullOrWhiteSpace(staff.Email) || !MailboxAddress.TryParse(staff.Email, out var recipient) ||
                recipient.Address.Length > 320) continue;
            var body = new StringBuilder().AppendLine($"Xin chào {staff.DisplayName},").AppendLine()
                .AppendLine($"{period.Name} ({period.StartDate:dd/MM/yyyy} – {period.EndDate:dd/MM/yyyy})");
            var total = 0m;
            foreach (var result in group.OrderBy(item => item.SalaryResult.Name, StringComparer.Ordinal).ThenBy(item => item.Id))
            {
                var lines = PayrollRules.OrderedLines(result).ToArray();
                var totalLine = PayrollRules.TotalLine(lines, line => line.Code);
                total += totalLine?.Value ?? 0m;
                body.AppendLine().AppendLine(result.SalaryResult.Name);
                foreach (var line in lines)
                {
                    var unit = PayrollRules.IsDayCount(line.Code) ? "ngày" : "VNĐ";
                    body.AppendLine($"{line.Name}: {line.Value.ToString("#,0.##", Vietnam)} {unit}");
                }
            }

            body.AppendLine().AppendLine($"Tổng thu nhập: {total.ToString("#,0.##", Vietnam)} VNĐ");
            repository.Enqueue(new SalaryEmailOutbox
            {
                Recipient = recipient.Address, Subject = $"THÔNG BÁO LƯƠNG THÁNG {month}", Body = body.ToString(),
                CreatedAt = now, NextAttemptAt = now
            });
            queued++;
        }

        if (queued == 0)
            throw new PersonnelValidationException("Kỳ lương chưa có kết quả cho nhân viên có email hợp lệ.");
        await unitOfWork.SaveChangesAsync(token);
        return queued;
    }
}
