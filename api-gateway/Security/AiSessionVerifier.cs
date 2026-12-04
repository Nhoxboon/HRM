using System.Net;
using System.Text.Json;

namespace gateway_dotnet.Security;

internal sealed record AiIdentity(Guid Id, Guid? StaffId, string Username, string[] Roles);

internal sealed class AiSessionVerifier(HttpClient client)
{
    public async Task<AiIdentity?> VerifyAsync(string authorization, CancellationToken cancellationToken)
    {
        // FastAPI tin header do Gateway cấp. Đọc /me để kiểm tra tài khoản và quyền hiện tại.
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/auth/me");
        request.Headers.TryAddWithoutValidation("Authorization", authorization);
        using var response = await client.SendAsync(request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AiIdentity>(cancellationToken)
            ?? throw new JsonException("HR API returned an empty identity.");
    }
}
