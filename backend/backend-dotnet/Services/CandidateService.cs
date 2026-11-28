using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

public sealed class CandidateService(HrmDbContext db, PersonnelMapper mapper)
{
    public Task<PageResponse<CandidateDto>> SearchAsync(CandidateSearchRequest request, CancellationToken token) =>
        SearchQueries.PageAsync(SearchQuery(request), request, mapper.Candidate, token);

    public async Task<IReadOnlyList<CandidateDto>> ExportAsync(CandidateSearchRequest request, CancellationToken token) =>
        (await SearchQuery(request).ToListAsync(token)).Select(mapper.Candidate).ToArray();

    public async Task<CandidateDto> GetAsync(Guid id, CancellationToken token) =>
        mapper.Candidate(await Active(ReadCandidates()).SingleOrDefaultAsync(item => item.Id == id, token) ?? throw Missing());

    public async Task<CandidateApplicationDto> GetPublicAsync(Guid accessId, CancellationToken token) =>
        mapper.Application(await Active(ReadCandidates()).SingleOrDefaultAsync(item => item.PublicAccessId == accessId, token)
            ?? throw Missing());

    public async Task<CandidateApplicationDto> VerifyAsync(VerifyCandidateRequest request, CancellationToken token)
    {
        var code = request.CandidateCode.Trim().ToUpperInvariant();
        var phone = request.PhoneNumber.Trim();
        var candidate = await Active(ReadCandidates()).SingleOrDefaultAsync(item =>
            item.PublicAccessId != null && item.CandidateCode == code && item.Person.PhoneNumber == phone, token);
        return mapper.Application(candidate ?? throw Missing());
    }

    public async Task<CandidateDto> SaveAsync(Guid? id, SaveCandidateRequest request, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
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
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return mapper.Candidate(item);
    }

    public async Task<CandidateApplicationDto> SavePublicAsync(Guid? accessId, CandidateApplicationRequest request,
        CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var item = await LoadForSaveAsync(accessId, isPublic: true, token);
        if (!accessId.HasValue)
        {
            var vietnam = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
            item.SubmissionDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, vietnam).DateTime);
            item.CandidateCode = $"CAND-{item.SubmissionDate:yyyyMMdd}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}";
        }
        await ApplyApplicationAsync(item, request, isPublic: true, token);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return mapper.Application(item);
    }

    public async Task<CandidateDto> UpdateScoreAsync(Guid id, decimal score, CancellationToken token)
    {
        var item = await Active(ReadCandidates(track: true)).SingleOrDefaultAsync(item => item.Id == id, token) ?? throw Missing();
        item.Score = score;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(token);
        return mapper.Candidate(item);
    }

    public async Task DeleteAsync(Guid id, CancellationToken token)
    {
        var item = await db.Candidates.FindAsync([id], token) ?? throw Missing();
        if (item.Voided) return;
        item.Voided = true;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(token);
    }

    private async Task<Candidate> LoadForSaveAsync(Guid? id, bool isPublic, CancellationToken token)
    {
        if (id.HasValue)
        {
            var query = Active(ReadCandidates(track: true));
            return await (isPublic ? query.Where(item => item.PublicAccessId == id) : query.Where(item => item.Id == id))
                .SingleOrDefaultAsync(token) ?? throw Missing();
        }
        var person = new Person();
        var candidate = new Candidate { Id = person.Id, Person = person, PublicAccessId = isPublic ? Guid.NewGuid() : null };
        db.Candidates.Add(candidate);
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
        var position = await db.Positions.SingleOrDefaultAsync(position => position.Id == positionId &&
            (!position.Voided || position.Id == item.PositionId), token)
            ?? throw new CatalogNotFoundException("Không tìm thấy vị trí ứng tuyển.");
        var requestId = request.RecruitmentRequest?.Id ?? request.RecruitmentRequestId;
        item.RecruitmentRequest = requestId.HasValue
            ? await db.RecruitmentRequests.SingleOrDefaultAsync(entry => entry.Id == requestId &&
                (!entry.Voided || entry.Id == item.RecruitmentRequestId), token)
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
        var files = db.Files.Where(file => !file.Voided);
        files = isPublic
            ? files.Where(file => file.CvAccessId == id && file.OwnerUserId == null && file.PublicCvPendingUntil > now)
            : files.Where(file => file.Id == id && file.OwnerUserId != null);
        var cv = await files.SingleOrDefaultAsync(token) ?? throw MissingCv();
        if (!CvDocumentTypes.IsSupported(cv.ContentType) || await db.Candidates.AnyAsync(
            other => other.Id != item.Id && other.CvFileId == cv.Id, token)) throw MissingCv();

        // FE upload trước rồi gửi ID. Khi gắn thành công, ID này chỉ dùng để xem đúng CV đó.
        cv.CvAccessId ??= Guid.NewGuid();
        cv.PublicCvPendingUntil = null;
        item.CvFile = cv;
        item.CvFileId = cv.Id;
    }

    private async Task<Staff?> FindStaffAsync(Guid? id, Guid? existingId, CancellationToken token) =>
        id.HasValue ? await RecruitmentRequestService.FindStaffAsync(db, id, existingId, token)
            ?? throw new CatalogNotFoundException("Không tìm thấy nhân viên.") : null;

    private IQueryable<Candidate> SearchQuery(CandidateSearchRequest request)
    {
        var query = ReadCandidates().Where(item => (item.Voided || item.Person.Voided) == (request.Voided ?? false));
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.CandidateCode, keyword) ||
                EF.Functions.ILike(item.Person.DisplayName, keyword) || EF.Functions.ILike(item.Person.Email!, keyword) ||
                EF.Functions.ILike(item.Person.PhoneNumber!, keyword));
        if (SearchQueries.Pattern(request.CandidateCode) is { } code)
            query = query.Where(item => EF.Functions.ILike(item.CandidateCode, code));
        if (SearchQueries.Pattern(request.PersonName) is { } name)
            query = query.Where(item => EF.Functions.ILike(item.Person.DisplayName, name));
        if (SearchQueries.Pattern(request.PersonEmail) is { } email)
            query = query.Where(item => EF.Functions.ILike(item.Person.Email!, email));
        if (SearchQueries.Pattern(request.PersonPhone) is { } phone)
            query = query.Where(item => EF.Functions.ILike(item.Person.PhoneNumber!, phone));
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
        if (request.PositionId is Guid positionId) query = query.Where(item => item.PositionId == positionId);
        if (request.IntroducerId is Guid introducerId) query = query.Where(item => item.IntroducerId == introducerId);
        if (request.RecruitmentRequestId is Guid requestId) query = query.Where(item => item.RecruitmentRequestId == requestId);
        if (request.CandidateStatus is int status) query = query.Where(item => item.CandidateStatus == status);
        if (request.FromDate is { } start)
        {
            var from = start.ToUniversalTime();
            query = query.Where(item => item.CreatedAt >= from);
        }
        if (request.ToDate is { } end)
        {
            var to = end.ToUniversalTime();
            query = query.Where(item => item.CreatedAt <= to);
        }
        return (request.SortBy switch
        {
            "id" => SearchQueries.Sort(query, request, item => item.Id),
            "candidateCode" => SearchQueries.Sort(query, request, item => item.CandidateCode),
            "candidateStatus" => SearchQueries.Sort(query, request, item => item.CandidateStatus),
            "displayName" => SearchQueries.Sort(query, request, item => item.Person.DisplayName),
            "submissionDate" => SearchQueries.Sort(query, request, item => item.SubmissionDate),
            "interviewDate" => SearchQueries.Sort(query, request, item => item.InterviewDate),
            "score" => SearchQueries.Sort(query, request, item => item.Score),
            "updatedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            _ => SearchQueries.Sort(query, request, item => item.CreatedAt)
        }).ThenBy(item => item.Id);
    }

    private IQueryable<Candidate> ReadCandidates(bool track = false) =>
        (track ? db.Candidates : db.Candidates.AsNoTracking()).Include(item => item.Person)
        .Include(item => item.Position).Include(item => item.RecruitmentRequest)
        .Include(item => item.Introducer).ThenInclude(item => item!.Person).Include(item => item.CvFile);

    private static IQueryable<Candidate> Active(IQueryable<Candidate> query) =>
        query.Where(item => !item.Voided && !item.Person.Voided);

    private static CatalogNotFoundException Missing() => new("Không tìm thấy hồ sơ ứng viên.");
    private static CatalogNotFoundException MissingCv() => new("Không tìm thấy CV hợp lệ hoặc CV đã được sử dụng.");
}
