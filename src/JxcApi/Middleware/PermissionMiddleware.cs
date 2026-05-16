using System.Security.Claims;

namespace JxcApi.Middleware;

public class PermissionMiddleware
{
    private readonly RequestDelegate _next;

    public PermissionMiddleware(RequestDelegate next) { _next = next; }

    public async Task InvokeAsync(HttpContext context)
    {
        // Skip auth endpoints
        if (context.Request.Path.StartsWithSegments("/api/auth"))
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

        // Admin has full access
        if (role == "Admin") { await _next(context); return; }

        // For other roles, check the path prefix
        var path = context.Request.Path.Value ?? "";
        var method = context.Request.Method;

        // Define role-based access rules
        bool allowed = (role, path, method) switch
        {
            ("Purchaser", var p, _) when p.Contains("/api/orders") && method != "DELETE" => true,
            ("Purchaser", var p, _) when p.Contains("/api/customers") => true,
            ("Purchaser", var p, _) when p.Contains("/api/products") && method == "GET" => true,

            ("Salesperson", var p, _) when p.Contains("/api/orders") && method != "DELETE" => true,
            ("Salesperson", var p, _) when p.Contains("/api/customers") => true,
            ("Salesperson", var p, _) when p.Contains("/api/products") && method == "GET" => true,

            ("WarehouseKeeper", var p, _) when p.Contains("/api/inventory") => true,
            ("WarehouseKeeper", var p, _) when p.Contains("/api/stock-checks") => true,
            ("WarehouseKeeper", var p, _) when p.Contains("/api/products") && method == "GET" => true,

            ("Finance", var p, _) when p.Contains("/api/reports") => true,
            ("Finance", var p, _) when p.Contains("/api/contracts") && method == "GET" => true,

            _ => false
        };

        if (!allowed)
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(new { message = "Forbidden" });
            return;
        }

        await _next(context);
    }
}
