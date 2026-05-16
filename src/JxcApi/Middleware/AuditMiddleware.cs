using System.Security.Claims;
using System.Text.Json;
using JxcApi.Data;
using JxcApi.Models;

namespace JxcApi.Middleware;

public class AuditMiddleware
{
    private readonly RequestDelegate _next;

    public AuditMiddleware(RequestDelegate next) { _next = next; }

    public async Task InvokeAsync(HttpContext context, AppDbContext db)
    {
        // Only log write operations
        if (context.Request.Method == "GET" || !context.Request.Path.StartsWithSegments("/api"))
        {
            await _next(context);
            return;
        }

        // Skip auth endpoint
        if (context.Request.Path.StartsWithSegments("/api/auth"))
        {
            await _next(context);
            return;
        }

        var userIdStr = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        int.TryParse(userIdStr, out int userId);

        var log = new AuditLog
        {
            UserId = userId,
            Action = context.Request.Method,
            EntityType = context.Request.Path.Value ?? "",
            IpAddress = context.Connection.RemoteIpAddress?.ToString() ?? "",
            CreatedAt = DateTime.UtcNow
        };

        // Extract entity ID from URL if present (e.g., /api/products/123 -> EntityType=products, EntityId=123)
        var segments = context.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();
        if (segments.Length >= 2)
        {
            log.EntityType = segments[1]; // "products", "orders", etc.
            if (segments.Length >= 3 && int.TryParse(segments[2], out int entityId))
                log.EntityId = entityId;
        }

        // Log minimal detail
        log.Detail = JsonSerializer.Serialize(new { method = context.Request.Method, path = context.Request.Path.Value });

        db.AuditLogs.Add(log);
        await db.SaveChangesAsync();

        await _next(context);
    }
}
