using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using Microsoft.EntityFrameworkCore;

namespace backend_dotnet.Repositories;

public sealed class AuthRepository(HrmDbContext db)
{
    public Task<AppUser?> FindByEmailAsync(string? login, CancellationToken cancellationToken) =>
        ReadAccounts().SingleOrDefaultAsync(item => item.NormalizedEmail == login, cancellationToken);

    public Task<AppUser?> FindByUsernameAsync(string? login, CancellationToken cancellationToken) =>
        ReadAccounts().SingleOrDefaultAsync(item => item.NormalizedUsername == login, cancellationToken);

    public Task<Guid?> FindActiveStaffIdAsync(Guid? personId, CancellationToken cancellationToken) =>
        db.Staff.Where(item => item.Id == personId && !item.Voided && !item.Person.Voided)
            .Select(item => (Guid?)item.Id).SingleOrDefaultAsync(cancellationToken);

    private static Task<AuthResponse?> ReadProfileAsync(IQueryable<AppUser> query, CancellationToken cancellationToken) =>
        query.Where(user => !user.Voided)
            .Select(user => new AuthResponse(null, "Bearer", user.Id,
                user.Person != null && !user.Person.Voided && user.Person.Staff != null && !user.Person.Staff.Voided
                    ? user.Person.Staff.Id : null, user.Username, user.Email,
                user.Roles.Where(role => !role.Voided && !role.Role.Voided)
                    .OrderBy(role => role.Role.Name).Select(role => role.Role.Name).ToArray()))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<AuthResponse?> GetSessionAsync(Guid id, Guid version, CancellationToken cancellationToken) =>
        ReadProfileAsync(db.Users.AsNoTracking().Where(user => user.Id == id && user.TokenVersion == version), cancellationToken);

    public Task<AuthResponse?> GetProfileAsync(Guid id, CancellationToken cancellationToken) =>
        ReadProfileAsync(db.Users.AsNoTracking().Where(user => user.Id == id), cancellationToken);

    private IQueryable<AppUser> ReadAccounts() =>
        db.Users.Where(item => !item.Voided).Include(item => item.Roles).ThenInclude(item => item.Role);
}
