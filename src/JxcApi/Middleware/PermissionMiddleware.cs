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
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(new { message = "无权限" });
            return;
        }

        // Restrict workflow-transition endpoints to admin/finance only
        var sensitiveActions = new[] { "/approve", "/ship", "/receive", "/return", "/sales-return" };
        if (sensitiveActions.Any(a => context.Request.Path.Value?.EndsWith(a) == true)
            && role != "管理员" && role != "财务")
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(new { message = "无权限执行此操作" });
            return;
        }

        // 管理员有完全权限
        if (role == "管理员") { await _next(context); return; }

        var method = context.Request.Method;

        // Define role-based access rules
        bool allowed = (role, method) switch
        {
            ("采购员", _) when context.Request.Path.StartsWithSegments("/api/orders") && method != "DELETE" => true,
            ("采购员", _) when context.Request.Path.StartsWithSegments("/api/customers") => true,
            ("采购员", "GET") when context.Request.Path.StartsWithSegments("/api/products") => true,
            ("采购员", "GET") when context.Request.Path.StartsWithSegments("/api/warehouses") => true,

            ("销售员", _) when context.Request.Path.StartsWithSegments("/api/orders") && method != "DELETE" => true,
            ("销售员", _) when context.Request.Path.StartsWithSegments("/api/customers") => true,
            ("销售员", "GET") when context.Request.Path.StartsWithSegments("/api/products") => true,
            ("销售员", _) when context.Request.Path.StartsWithSegments("/api/contracts") => true,
            ("销售员", "GET") when context.Request.Path.StartsWithSegments("/api/warehouses") => true,

            ("仓管员", _) when context.Request.Path.StartsWithSegments("/api/inventory") => true,
            ("仓管员", _) when context.Request.Path.StartsWithSegments("/api/stock-checks") => true,
            ("仓管员", "GET") when context.Request.Path.StartsWithSegments("/api/products") => true,
            ("仓管员", "GET") when context.Request.Path.StartsWithSegments("/api/warehouses") => true,

            ("财务", _) when context.Request.Path.StartsWithSegments("/api/reports") => true,
            ("财务", "GET") when context.Request.Path.StartsWithSegments("/api/contracts") => true,
            ("财务", "GET") when context.Request.Path.StartsWithSegments("/api/orders") => true,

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
