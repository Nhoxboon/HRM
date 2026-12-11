using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class PositionRepository(HrmDbContext db)
{
    public Task<PageResponse<PositionDto>> SearchAsync(PositionSearchRequest request, Func<Position, PositionDto> map,
        CancellationToken cancellationToken)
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
        return SearchQueries.PageAsync(ordered.ThenBy(item => item.Id), request, map, cancellationToken);
    }

    public Task<List<Position>> ListActiveAsync(Guid? departmentId, CancellationToken cancellationToken)
    {
        var positions = ReadPositions().Where(item => !item.Voided);
        if (departmentId.HasValue) positions = positions.Where(item => item.DepartmentId == departmentId);
        return positions.OrderBy(item => item.Name).ThenBy(item => item.Id).ToListAsync(cancellationToken);
    }

    public Task<List<CatalogOptionDto>> ListPublicOptionsAsync(CancellationToken cancellationToken) =>
        db.Positions.AsNoTracking().Where(item => !item.Voided).OrderBy(item => item.Name).ThenBy(item => item.Id)
            .Select(item => new CatalogOptionDto(item.Id, item.Name)).ToListAsync(cancellationToken);

    public Task<Position?> FindDetailsAsync(Guid id, CancellationToken cancellationToken) =>
        ReadPositions().SingleOrDefaultAsync(item => item.Id == id && !item.Voided, cancellationToken);

    public Task<Position?> FindForUpdateAsync(Guid positionId, CancellationToken cancellationToken) =>
        db.Positions.SingleOrDefaultAsync(item => item.Id == positionId && !item.Voided, cancellationToken);

    public Task<Department?> FindAllowedDepartmentAsync(Guid assignedId, Guid? currentDepartmentId,
        CancellationToken cancellationToken) =>
        db.Departments.SingleOrDefaultAsync(item => item.Id == assignedId &&
            (!item.Voided || item.Id == currentDepartmentId), cancellationToken);

    public Task<Staff?> FindActiveStaffAsync(Guid assignedStaffId, CancellationToken cancellationToken) =>
        db.Staff.Include(item => item.Person)
            .SingleOrDefaultAsync(item => item.Id == assignedStaffId && !item.Voided && !item.Person.Voided,
                cancellationToken);

    public void Add(Position position) =>
        db.Positions.Add(position);

    public ValueTask<Position?> FindForDeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.Positions.FindAsync([id], cancellationToken);

    private IQueryable<Position> ReadPositions() => db.Positions.AsNoTracking()
        .Include(item => item.Department).Include(item => item.Staff).ThenInclude(item => item!.Person);
}
