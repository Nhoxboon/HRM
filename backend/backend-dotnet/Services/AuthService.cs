using System.IdentityModel.Tokens.Jwt;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;
using backend_dotnet.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace backend_dotnet.Services;

// Service Core: xác minh thông tin đăng nhập và cấp JWT. Controller không xử lý hash hay chữ ký.
public sealed class AuthService(AuthRepository repository, HrmUnitOfWork unitOfWork, IPasswordHasher<AppUser> passwords,
    IOptions<JwtSettings> options)
{
    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var login = AccountQueries.Normalize(request.Username);
        // React gửi email ở trường username. Ưu tiên email, rồi dùng tên đăng nhập cho các client hiện có.
        var user = login.Contains('@')
            ? await repository.FindByEmailAsync(login, cancellationToken)
            : null;
        user ??= await repository.FindByUsernameAsync(login, cancellationToken);

        if (user is null || passwords.VerifyHashedPassword(user, user.PasswordHash, request.Password)
            == PasswordVerificationResult.Failed)
        {
            throw new AccountException(AccountError.Unauthorized, "Tên đăng nhập hoặc mật khẩu không đúng.");
        }

        user.LastLoginTime = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);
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
        var staffId = await repository.FindActiveStaffIdAsync(user.PersonId, cancellationToken);
        return new AuthResponse(token, "Bearer", user.Id, staffId, user.Username, user.Email, roles);
    }

    public Task<AuthResponse?> ValidateSessionAsync(Guid id, Guid version, CancellationToken cancellationToken) =>
        repository.GetSessionAsync(id, version, cancellationToken);

    public async Task<AuthResponse> GetCurrentAsync(Guid id, CancellationToken cancellationToken) =>
        await repository.GetProfileAsync(id, cancellationToken)
        ?? throw new AccountException(AccountError.Unauthorized, "Tài khoản không còn hoạt động.");
}
