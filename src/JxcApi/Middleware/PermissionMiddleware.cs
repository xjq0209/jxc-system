using System.Security.Claims;

namespace JxcApi.Middleware;

public class PermissionMiddleware
{
    private readonly RequestDelegate _next;

    public PermissionMiddleware(RequestDelegate next) { _next = next; }

    public async Task InvokeAsync(HttpContext context)
    {
        // Skip auth endpoints and health check
        if (context.Request.Path.StartsWithSegments("/api/auth") ||
            context.Request.Path.StartsWithSegments("/api/health"))
        {
            await _next(context);
            return;
        }

        var role = context.User.FindFirst(ClaimTypes.Role)?.Value;
        if (string.IsNullOrEmpty(role))
        {
            context.Response.StatusCode = 401;
            return;
        }

        // 管理员有完全权限
        if (role == "管理员") { await _next(context); return; }

        // For other roles, check the path prefix
        var path = context.Request.Path.Value ?? "";
        var method = context.Request.Method;

        // Define role-based access rules
        bool allowed = (role, path, method) switch
        {
            ("采购员", var p, _) when p.Contains("/api/orders") && method != "DELETE" => true,
            ("采购员", var p, _) when p.Contains("/api/customers") => true,
            ("采购员", var p, _) when p.Contains("/api/products") && method == "GET" => true,

            ("销售员", var p, _) when p.Contains("/api/orders") && method != "DELETE" => true,
            ("销售员", var p, _) when p.Contains("/api/customers") => true,
            ("销售员", var p, _) when p.Contains("/api/products") && method == "GET" => true,

            ("仓管员", var p, _) when p.Contains("/api/inventory") => true,
            ("仓管员", var p, _) when p.Contains("/api/stock-checks") => true,
            ("仓管员", var p, _) when p.Contains("/api/products") && method == "GET" => true,

            ("财务", var p, _) when p.Contains("/api/reports") => true,
            ("财务", var p, _) when p.Contains("/api/contracts") && method == "GET" => true,

            _ => false
        };

        if (!allowed)
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(new { message = "无权限" });
            return;
        }

        await _next(context);
    }
}
