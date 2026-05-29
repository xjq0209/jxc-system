using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;

namespace JxcApi.Controllers;

[ApiController, Route("api/audit-logs")]
public class AuditLogsController : ControllerBase
{
    private readonly AppDbContext _db;
    public AuditLogsController(AppDbContext db) { _db = db; }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        int? userId, DateTime? startDate, DateTime? endDate, string? entityType,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        var q = _db.AuditLogs.Include(l => l.User).AsQueryable();

        if (userId.HasValue)
            q = q.Where(l => l.UserId == userId.Value);
        if (startDate.HasValue)
            q = q.Where(l => l.CreatedAt >= startDate.Value);
        if (endDate.HasValue)
            q = q.Where(l => l.CreatedAt <= endDate.Value);
        if (!string.IsNullOrWhiteSpace(entityType))
            q = q.Where(l => l.EntityType == entityType);

        var total = await q.CountAsync();
        var items = await q.OrderByDescending(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(l => new AuditLogDto
            {
                Id = l.Id,
                UserName = l.User != null ? l.User.DisplayName : "",
                Action = l.Action,
                EntityType = l.EntityType,
                EntityId = l.EntityId,
                Detail = l.Detail,
                IpAddress = l.IpAddress,
                CreatedAt = l.CreatedAt
            })
            .ToListAsync();

        return Ok(new { total, page, pageSize, items });
    }
}

public class AuditLogDto
{
    public int Id { get; set; }
    public string UserName { get; set; } = "";
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public int EntityId { get; set; }
    public string Detail { get; set; } = "{}";
    public string IpAddress { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
