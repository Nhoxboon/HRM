using System.IdentityModel.Tokens.Jwt;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Entities;
using backend_dotnet.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace backend_dotnet.Services;

// Service Core: xác minh thông tin đăng nhập và cấp JWT. Controller không xử lý hash hay chữ ký.
public sealed class AuthService(HrmDbContext db, IPasswordHasher<AppUser> passwords, IOptions<JwtSettings> options)
{
    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var login = AccountQueries.Normalize(request.Username);
        var accounts = db.Users.Where(item => !item.Voided).Include(item => item.Roles).ThenInclude(item => item.Role);
        // React gửi email ở trường username. Ưu tiên email, rồi dùng tên đăng nhập cho các client hiện có.
        var user = login.Contains('@')
            ? await accounts.SingleOrDefaultAsync(item => item.NormalizedEmail == login, cancellationToken)
            : null;
        user ??= await accounts.SingleOrDefaultAsync(item => item.NormalizedUsername == login, cancellationToken);

        if (user is null || passwords.VerifyHashedPassword(user, user.PasswordHash, request.Password)
            == PasswordVerificationResult.Failed)
        {
            throw new AccountException(AccountError.Unauthorized, "Tên đăng nhập hoặc mật khẩu không đúng.");
        }

        user.LastLoginTime = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        var roles = user.Roles.Where(item => !item.Voided && !item.Role.Voided)
            .Select(item => item.Role.Name).Order(StringComparer.Ordinal).ToArray();
        var settings = options.Value;
        var now = DateTime.UtcNow;
        var payload = new JwtPayload(settings.Issuer, settings.Audience, null, now,
            now.AddMinutes(settings.LifetimeMinutes), now)
        {
            [JwtRegisteredClaimNames.Sub] = user.Username,
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            [JwtAuthentication.UserId] = user.Id.ToString(),
            [JwtAuthentication.TokenVersion] = user.TokenVersion.ToString(),
            [JwtAuthentication.Roles] = roles
        };
        var header = new JwtHeader(new SigningCredentials(settings.GetKey(), SecurityAlgorithms.HmacSha256));
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(header, payload));
        var staffId = await db.Staff.Where(item => item.Id == user.PersonId && !item.Voided && !item.Person.Voided)
            .Select(item => (Guid?)item.Id).SingleOrDefaultAsync(cancellationToken);
        return new AuthResponse(token, "Bearer", user.Id, staffId, user.Username, user.Email, roles);
    }

    public Task<AuthResponse?> ValidateSessionAsync(Guid id, Guid version, CancellationToken cancellationToken) =>
        ReadProfileAsync(db.Users.AsNoTracking().Where(user => user.Id == id && user.TokenVersion == version),
            cancellationToken);

    public async Task<AuthResponse> GetCurrentAsync(Guid id, CancellationToken cancellationToken) =>
        await ReadProfileAsync(db.Users.AsNoTracking().Where(user => user.Id == id), cancellationToken)
        ?? throw new AccountException(AccountError.Unauthorized, "Tài khoản không còn hoạt động.");

    private static Task<AuthResponse?> ReadProfileAsync(IQueryable<AppUser> query, CancellationToken cancellationToken) =>
        query.Where(user => !user.Voided)
            .Select(user => new AuthResponse(null, "Bearer", user.Id,
                user.Person != null && !user.Person.Voided && user.Person.Staff != null && !user.Person.Staff.Voided
                    ? user.Person.Staff.Id : null, user.Username, user.Email,
                user.Roles.Where(role => !role.Voided && !role.Role.Voided)
                    .OrderBy(role => role.Role.Name).Select(role => role.Role.Name).ToArray()))
            .SingleOrDefaultAsync(cancellationToken);
}
