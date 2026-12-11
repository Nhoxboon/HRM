using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;

namespace backend_dotnet.Services;

public sealed class RecruitmentRequestService(RecruitmentRequestRepository repository, StaffRepository staff,
    HrmUnitOfWork unitOfWork)
{
    public Task<PageResponse<RecruitmentRequestDto>> SearchAsync(RecruitmentSearchRequest request, CancellationToken token) =>
        repository.SearchAsync(request, ToDto, token);

    public async Task<IReadOnlyList<RecruitmentRequestDto>> ExportAsync(RecruitmentSearchRequest request,
        CancellationToken token) => (await repository.SearchAllAsync(request, token)).Select(ToDto).ToArray();

    public async Task<IReadOnlyList<CatalogOptionDto>> PublicOptionsAsync(CancellationToken token) =>
        await repository.ListPublicOptionsAsync(token);

    public async Task<RecruitmentRequestDto> GetAsync(Guid id, CancellationToken token) =>
        ToDto(await repository.FindDetailsAsync(id, token)
            ?? throw Missing());

    public async Task<RecruitmentRequestDto> SaveAsync(Guid? id, SaveRecruitmentRequest request, CancellationToken token)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var item = id is Guid requestId
            ? await repository.FindForUpdateAsync(requestId, token)
                ?? throw Missing()
            : new RecruitmentRequest();

        var positionId = request.Position?.Id ?? request.PositionId;
        var proposerId = request.Proposer?.Id ?? request.ProposerId;
        var position = await repository.FindAssignablePositionAsync(positionId, item.PositionId, token)
            ?? throw new CatalogNotFoundException("Không tìm thấy vị trí cần tuyển.");
        var proposer = await staff.FindAssignableAsync(proposerId, item.ProposerId, token)
            ?? throw new CatalogNotFoundException("Không tìm thấy nhân viên đề xuất.");

        // Giữ cùng một vị trí giữa yêu cầu và các ứng viên đang liên kết với yêu cầu đó.
        if (id.HasValue && item.PositionId != position.Id && await repository.HasActiveCandidatesAsync(item.Id, token))
            throw new PersonnelValidationException("Yêu cầu đã có ứng viên. Không thể đổi vị trí cần tuyển.");

        item.Code = request.Code.Trim();
        item.Name = request.Name.Trim();
        item.Request = request.Request.Trim();
        item.Description = request.Description ?? item.Description;
        item.ProposalDate = request.ProposalDate!.Value;
        item.PositionId = position.Id;
        item.Position = position;
        item.ProposerId = proposer.Id;
        item.Proposer = proposer;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        if (!id.HasValue) repository.Add(item);
        await unitOfWork.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return ToDto(item);
    }

    public async Task DeleteAsync(Guid id, CancellationToken token)
    {
        var item = await repository.FindForDeleteAsync(id, token) ?? throw Missing();
        if (item.Voided) return;
        item.Voided = true;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(token);
    }

    private static RecruitmentRequestDto ToDto(RecruitmentRequest item) => new(item.Id, item.Code,
        item.Name, item.ProposalDate, item.Request, item.PositionId, new(item.PositionId, item.Position.Name),
        item.ProposerId, PersonnelMapper.StaffSummary(item.Proposer), item.Description, item.Voided,
        item.CreatedAt, item.UpdatedAt)
    { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };

    private static CatalogNotFoundException Missing() => new("Không tìm thấy yêu cầu tuyển dụng.");
}
