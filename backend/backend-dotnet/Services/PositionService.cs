using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Services;

// Service Core: validate quan hệ Phòng ban, tạo mã và xử lý xóa mềm.
public sealed class PositionService(HrmDbContext db)
{
    public Task<PageResponse<PositionDto>> SearchAsync(PositionSearchRequest request, CancellationToken cancellationToken)
    {
        var query = ReadPositions().Where(item => item.Voided == (request.Voided ?? false));
        if (SearchQueries.Pattern(request.Keyword) is { } keyword)
            query = query.Where(item => EF.Functions.ILike(item.Code, keyword) || EF.Functions.ILike(item.Name, keyword));
        if (SearchQueries.Pattern(request.Code) is { } code)
            query = query.Where(item => EF.Functions.ILike(item.Code, code));
        if (SearchQueries.Pattern(request.Name) is { } name)
            query = query.Where(item => EF.Functions.ILike(item.Name, name));
        if (request.Id is Guid id) query = query.Where(item => item.Id == id);
        if (request.DepartmentId is Guid departmentId) query = query.Where(item => item.DepartmentId == departmentId);
        if (request.IsMain is bool isMain) query = query.Where(item => item.IsMain == isMain);
        if (request.StaffId is Guid staffId)
            query = query.Where(item => item.StaffId == staffId && !item.Staff!.Voided && !item.Staff.Person.Voided);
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

        var ordered = request.SortBy switch
        {
            "id" => SearchQueries.Sort(query, request, item => item.Id),
            "code" => SearchQueries.Sort(query, request, item => item.Code),
            "name" => SearchQueries.Sort(query, request, item => item.Name),
            "updatedAt" => SearchQueries.Sort(query, request, item => item.UpdatedAt),
            "isMain" => SearchQueries.Sort(query, request, item => item.IsMain),
            _ => SearchQueries.Sort(query, request, item => item.CreatedAt)
        };
        return SearchQueries.PageAsync(ordered.ThenBy(item => item.Id), request, ToDto, cancellationToken);
    }

    public async Task<IReadOnlyList<PositionDto>> GetAllAsync(Guid? departmentId, CancellationToken cancellationToken)
    {
        var query = ReadPositions().Where(item => !item.Voided);
        if (departmentId.HasValue) query = query.Where(item => item.DepartmentId == departmentId);
        return (await query.OrderBy(item => item.Name).ThenBy(item => item.Id).ToListAsync(cancellationToken))
            .Select(ToDto).ToArray();
    }

    public async Task<IReadOnlyList<CatalogOptionDto>> PublicOptionsAsync(CancellationToken cancellationToken) =>
        await db.Positions.AsNoTracking().Where(item => !item.Voided).OrderBy(item => item.Name).ThenBy(item => item.Id)
            .Select(item => new CatalogOptionDto(item.Id, item.Name)).ToListAsync(cancellationToken);

    public async Task<PositionDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        ToDto(await ReadPositions().SingleOrDefaultAsync(item => item.Id == id && !item.Voided, cancellationToken)
            ?? throw MissingPosition(id));

    public async Task<PositionDto> SaveAsync(Guid? id, SavePositionRequest request, CancellationToken cancellationToken)
    {
        var position = id is Guid positionId
            ? await db.Positions.SingleOrDefaultAsync(item => item.Id == positionId && !item.Voided, cancellationToken)
                ?? throw MissingPosition(positionId)
            : new Position { Code = "", Name = request.Name.Trim() };

        // React có thể gửi department lồng hoặc departmentId phẳng.
        var departmentId = request.Department?.Id ?? request.DepartmentId;
        position.Department = departmentId is Guid assignedId
            ? await db.Departments.SingleOrDefaultAsync(item => item.Id == assignedId &&
                (!item.Voided || item.Id == position.DepartmentId), cancellationToken)
                ?? throw new DepartmentNotFoundException(assignedId)
            : null;
        position.DepartmentId = departmentId;
        var staffId = request.Staff?.Id ?? request.StaffId;
        position.Staff = staffId is Guid assignedStaffId
            ? await db.Staff.Include(item => item.Person)
                .SingleOrDefaultAsync(item => item.Id == assignedStaffId && !item.Voided && !item.Person.Voided,
                    cancellationToken) ?? throw new CatalogNotFoundException($"Không tìm thấy nhân viên với ID: {staffId}.")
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
            db.Positions.Add(position);
        }
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(position);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var position = await db.Positions.FindAsync([id], cancellationToken) ?? throw MissingPosition(id);
        if (position.Voided) return;
        position.Voided = true;
        position.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<Position> ReadPositions() => db.Positions.AsNoTracking()
        .Include(item => item.Department).Include(item => item.Staff).ThenInclude(item => item!.Person);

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
