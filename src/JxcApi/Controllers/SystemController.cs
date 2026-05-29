using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class SystemController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;

    public SystemController(AppDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    /// <summary>
    /// GET /api/system/backup — 下载数据库备份文件
    /// </summary>
    [HttpGet("backup")]
    public IActionResult Backup()
    {
        // 直接找 exe 同目录下的 jxcsystem.db
        var dbDir = AppContext.BaseDirectory;
        var dbFiles = System.IO.Directory.GetFiles(dbDir, "jxcsystem.db");
        if (dbFiles.Length == 0)
        {
            // 也查项目目录（dotnet run 场景）
            dbFiles = System.IO.Directory.GetFiles(Path.Combine(dbDir, "..", "..", ".."), "jxcsystem.db");
        }
        if (dbFiles.Length == 0)
            return NotFound(new { message = "数据库文件未找到" });

        var fullPath = dbFiles[0];

        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return File(stream, "application/octet-stream", $"jxcsystem_backup_{timestamp}.db");
    }

    /// <summary>
    /// GET /api/system/stats — 系统统计数据（首页仪表盘用）
    /// </summary>
    [HttpGet("stats")]
    public async Task<IActionResult> Stats()
    {
        var productCount = await _db.Products.CountAsync();
        var customerCount = await _db.Customers.CountAsync();
        var orderCount = await _db.Orders.CountAsync();
        var inventoryCount = (await _db.Inventories.ToListAsync()).Sum(i => i.Quantity);
        var userCount = await _db.Users.CountAsync();

        return Ok(new
        {
            productCount,
            customerCount,
            orderCount,
            inventoryCount,
            userCount,
            timestamp = DateTime.UtcNow
        });
    }
}
