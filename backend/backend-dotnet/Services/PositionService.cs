using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;

namespace backend_dotnet.Services;

// Service Core: validate quan hệ Phòng ban, tạo mã và xử lý xóa mềm.
public sealed class PositionService(PositionRepository repository, HrmUnitOfWork unitOfWork)
{
    public Task<PageResponse<PositionDto>> SearchAsync(PositionSearchRequest request, CancellationToken cancellationToken) =>
        repository.SearchAsync(request, ToDto, cancellationToken);

    public async Task<IReadOnlyList<PositionDto>> GetAllAsync(Guid? departmentId, CancellationToken cancellationToken)
    {
        return (await repository.ListActiveAsync(departmentId, cancellationToken))
            .Select(ToDto).ToArray();
    }

    public async Task<IReadOnlyList<CatalogOptionDto>> PublicOptionsAsync(CancellationToken cancellationToken) =>
        await repository.ListPublicOptionsAsync(cancellationToken);

    public async Task<PositionDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        ToDto(await repository.FindDetailsAsync(id, cancellationToken)
            ?? throw MissingPosition(id));

    public async Task<PositionDto> SaveAsync(Guid? id, SavePositionRequest request, CancellationToken cancellationToken)
    {
        var position = id is Guid positionId
            ? await repository.FindForUpdateAsync(positionId, cancellationToken)
                ?? throw MissingPosition(positionId)
            : new Position { Code = "", Name = request.Name.Trim() };

        // React có thể gửi department lồng hoặc departmentId phẳng.
        var departmentId = request.Department?.Id ?? request.DepartmentId;
        position.Department = departmentId is Guid assignedId
            ? await repository.FindAllowedDepartmentAsync(assignedId, position.DepartmentId, cancellationToken)
                ?? throw new DepartmentNotFoundException(assignedId)
            : null;
        position.DepartmentId = departmentId;
        var staffId = request.Staff?.Id ?? request.StaffId;
        position.Staff = staffId is Guid assignedStaffId
            ? await repository.FindActiveStaffAsync(assignedStaffId, cancellationToken) ?? throw new CatalogNotFoundException($"Không tìm thấy nhân viên với ID: {staffId}.")
            : null;
        position.StaffId = staffId;
        position.Name = request.Name.Trim();
        position.Description = request.Description;
        position.IsMain = request.IsMain;
        position.UpdatedAt = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.Code)) position.Code = request.Code.Trim();
        if (!id.HasValue)
        {
            if (position.Code.Length == 0) position.Code = $"POS-{position.Id:N}";
            repository.Add(position);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(position);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var position = await repository.FindForDeleteAsync(id, cancellationToken) ?? throw MissingPosition(id);
        if (position.Voided) return;
        position.Voided = true;
        position.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static CatalogNotFoundException MissingPosition(Guid id) => new($"Không tìm thấy vị trí với ID: {id}.");

    private static PositionDto ToDto(Position item)
    {
        var department = item.Department is { } owner
            ? new DepartmentDto(owner.Id, owner.Code, owner.Name, owner.Description, owner.ParentId,
                owner.Voided, owner.CreatedAt, owner.UpdatedAt)
            { CreatedBy = owner.CreatedBy, UpdatedBy = owner.UpdatedBy }
            : null;
        var staff = item.Staff is { Voided: false, Person.Voided: false } assigned
            ? PersonnelMapper.StaffSummary(assigned) : null;
        return new PositionDto(item.Id, item.Code, item.Name, item.Description, item.IsMain, item.DepartmentId,
            department, item.Voided, item.CreatedAt, item.UpdatedAt, staff?.Id, staff)
        { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };
    }
}
