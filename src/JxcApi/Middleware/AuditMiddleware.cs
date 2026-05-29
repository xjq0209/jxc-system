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

        await _next(context);

        var log = new AuditLog
        {
            UserId = userId > 0 ? userId : null,
            Action = context.Request.Method,
            EntityType = context.Request.Path.Value ?? "",
            IpAddress = context.Connection.RemoteIpAddress?.ToString() ?? "",
            CreatedAt = DateTime.UtcNow
        };

        var segments = context.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();
        if (segments.Length >= 2)
        {
            log.EntityType = segments[1];
            if (segments.Length >= 3 && int.TryParse(segments[2], out int entityId))
                log.EntityId = entityId;
        }

        log.Detail = JsonSerializer.Serialize(new { method = context.Request.Method, path = context.Request.Path.Value, status = context.Response.StatusCode });

        if (context.Response.StatusCode < 400)
        {
            db.AuditLogs.Add(log);
            await db.SaveChangesAsync();
        }
    }
}
