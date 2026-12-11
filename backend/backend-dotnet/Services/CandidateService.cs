using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;

namespace backend_dotnet.Services;

public sealed class CandidateService(CandidateRepository repository, StaffRepository staff, HrmUnitOfWork unitOfWork,
    PersonnelMapper mapper)
{
    public Task<PageResponse<CandidateDto>> SearchAsync(CandidateSearchRequest request, CancellationToken token) =>
        repository.SearchAsync(request, mapper.Candidate, token);

    public async Task<IReadOnlyList<CandidateDto>> ExportAsync(CandidateSearchRequest request, CancellationToken token) =>
        (await repository.SearchAllAsync(request, token)).Select(mapper.Candidate).ToArray();

    public async Task<CandidateDto> GetAsync(Guid id, CancellationToken token) =>
        mapper.Candidate(await repository.FindDetailsAsync(id, token) ?? throw Missing());

    public async Task<CandidateApplicationDto> GetPublicAsync(Guid accessId, CancellationToken token) =>
        mapper.Application(await repository.FindPublicAsync(accessId, token)
            ?? throw Missing());

    public async Task<CandidateApplicationDto> VerifyAsync(VerifyCandidateRequest request, CancellationToken token)
    {
        var code = request.CandidateCode.Trim().ToUpperInvariant();
        var phone = request.PhoneNumber.Trim();
        var candidate = await repository.FindVerifiedAsync(code, phone, token);
        return mapper.Application(candidate ?? throw Missing());
    }

    public async Task<CandidateDto> SaveAsync(Guid? id, SaveCandidateRequest request, CancellationToken token)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var item = await LoadForSaveAsync(id, isPublic: false, token);
        var code = request.CandidateCode.Trim().ToUpperInvariant();
        if (item.PublicAccessId.HasValue && item.CandidateCode != code)
            throw new PersonnelValidationException("Mã đã cấp cho hồ sơ nộp trực tuyến không thể thay đổi.");
        item.CandidateCode = code;
        item.SubmissionDate = request.SubmissionDate!.Value;
        item.InterviewDate = request.InterviewDate;
        item.OnboardDate = request.OnboardDate;
        item.CandidateStatus = request.CandidateStatus ?? item.CandidateStatus;
        item.Introducer = await FindStaffAsync(request.Introducer?.Id ?? request.IntroducerId, item.IntroducerId, token);
        item.IntroducerId = item.Introducer?.Id;
        if ((request.Staff?.Id ?? request.StaffId) is Guid staffId)
        {
            item.Staff = await FindStaffAsync(staffId, item.StaffId, token);
            item.StaffId = item.Staff?.Id;
        }

        await ApplyApplicationAsync(item, request, isPublic: false, token);
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return mapper.Candidate(item);
    }

    public async Task<CandidateApplicationDto> SavePublicAsync(Guid? accessId, CandidateApplicationRequest request,
        CancellationToken token)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var item = await LoadForSaveAsync(accessId, isPublic: true, token);
        if (!accessId.HasValue)
        {
            var vietnam = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
            item.SubmissionDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, vietnam).DateTime);
            item.CandidateCode = $"CAND-{item.SubmissionDate:yyyyMMdd}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}";
        }
        await ApplyApplicationAsync(item, request, isPublic: true, token);
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return mapper.Application(item);
    }

    public async Task<CandidateDto> UpdateScoreAsync(Guid id, decimal score, CancellationToken token)
    {
        var item = await repository.FindForScoringAsync(id, token) ?? throw Missing();
        item.Score = score;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(token);
        return mapper.Candidate(item);
    }

    public async Task DeleteAsync(Guid id, CancellationToken token)
    {
        var item = await repository.FindForDeleteAsync(id, token) ?? throw Missing();
        if (item.Voided) return;
        item.Voided = true;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(token);
    }

    private async Task<Candidate> LoadForSaveAsync(Guid? id, bool isPublic, CancellationToken token)
    {
        if (id.HasValue)
        {
            return await repository.FindForSaveAsync(id.Value, isPublic, token) ?? throw Missing();
        }
        var person = new Person();
        var candidate = new Candidate { Id = person.Id, Person = person, PublicAccessId = isPublic ? Guid.NewGuid() : null };
        repository.Add(candidate);
        return candidate;
    }

    private async Task ApplyApplicationAsync(Candidate item, CandidateApplicationRequest request, bool isPublic,
        CancellationToken token)
    {
        PersonService.ApplyFields(item.Person, request, preserveOmitted: true);
        item.Person.PhoneNumber = item.Person.PhoneNumber?.Trim();
        if (string.IsNullOrWhiteSpace(item.Person.PhoneNumber))
            throw new PersonnelValidationException("Cần nhập số điện thoại ứng viên.");
        if (!string.IsNullOrWhiteSpace(item.Person.Email) && !new EmailAddressAttribute().IsValid(item.Person.Email.Trim()))
            throw new PersonnelValidationException("Email ứng viên không hợp lệ.");
        item.Person.Email = item.Person.Email?.Trim();

        var positionId = request.Position?.Id ?? request.PositionId;
        var position = await repository.FindAssignablePositionAsync(positionId, item.PositionId, token)
            ?? throw new CatalogNotFoundException("Không tìm thấy vị trí ứng tuyển.");
        var requestId = request.RecruitmentRequest?.Id ?? request.RecruitmentRequestId;
        item.RecruitmentRequest = requestId.HasValue
            ? await repository.FindAssignableRequestAsync(requestId.Value, item.RecruitmentRequestId, token)
                ?? throw new CatalogNotFoundException("Không tìm thấy yêu cầu tuyển dụng.")
            : null;
        if (item.RecruitmentRequest is { } recruitment && recruitment.PositionId != position.Id)
            throw new PersonnelValidationException("Vị trí ứng tuyển phải khớp với yêu cầu tuyển dụng.");

        item.Position = position;
        item.PositionId = position.Id;
        item.RecruitmentRequestId = item.RecruitmentRequest?.Id;
        item.DesiredPay = request.DesiredPay;
        item.PossibleWorkingDate = request.PossibleWorkingDate;
        item.WorkExperience = request.WorkExperience;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if ((request.CvFile?.Id ?? request.CvFileId) is Guid cvId)
            await AttachCvAsync(item, cvId, isPublic, token);
    }

    private async Task AttachCvAsync(Candidate item, Guid id, bool isPublic, CancellationToken token)
    {
        if (item.CvFile is { Voided: false } current &&
            (current.CvAccessId == id || (!isPublic && current.Id == id))) return;

        var now = DateTimeOffset.UtcNow;
        var cv = await repository.FindCvAsync(id, isPublic, now, token) ?? throw MissingCv();
        if (!CvDocumentTypes.IsSupported(cv.ContentType) || await repository.IsCvUsedByAnotherCandidateAsync(item.Id, cv.Id, token)) throw MissingCv();

        // FE upload trước rồi gửi ID. Khi gắn thành công, ID này chỉ dùng để xem đúng CV đó.
        cv.CvAccessId ??= Guid.NewGuid();
        cv.PublicCvPendingUntil = null;
        item.CvFile = cv;
        item.CvFileId = cv.Id;
    }

    private async Task<Staff?> FindStaffAsync(Guid? id, Guid? existingId, CancellationToken token) =>
        id.HasValue ? await staff.FindAssignableAsync(id, existingId, token)
            ?? throw new CatalogNotFoundException("Không tìm thấy nhân viên.") : null;

    private static CatalogNotFoundException Missing() => new("Không tìm thấy hồ sơ ứng viên.");
    private static CatalogNotFoundException MissingCv() => new("Không tìm thấy CV hợp lệ hoặc CV đã được sử dụng.");
}
