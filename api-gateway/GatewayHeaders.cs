using gateway_dotnet.Security;
using Yarp.ReverseProxy.Transforms;

namespace gateway_dotnet;

internal static class GatewayHeaders
{
    public static ValueTask ApplyAsync(RequestTransformContext context, bool forwardToAi)
    {
        var headers = context.ProxyRequest.Headers;
        // Header nhận dạng luôn do Gateway cấp. Giá trị từ trình duyệt bị loại trước khi proxy.
        headers.Remove("X-Auth-Username");
        headers.Remove("X-Auth-Roles");
        headers.Remove("X-Gateway-Source");
        headers.Add("X-Gateway-Source", "api-gateway");

        if (forwardToAi)
        {
            var identity = context.HttpContext.Features.Get<AiIdentity>();
            if (identity is null)
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return ValueTask.CompletedTask;
            }

            headers.Remove("Authorization");
            headers.Add("X-Auth-Username", identity.Username);
            var roles = identity.Roles.Where(role => !role.Contains(',') && !role.Any(char.IsControl));
            headers.Add("X-Auth-Roles", string.Join(',', roles));
        }

        return ValueTask.CompletedTask;
    }
}
