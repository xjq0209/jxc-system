using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;
using JxcApi.Models;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class InventoryController : ControllerBase
{
    private readonly AppDbContext _db;
    public InventoryController(AppDbContext db) { _db = db; }

    /// <summary>
    /// GET api/inventory — current stock with Product & Warehouse, optional keyword / warehouseId / lowStock
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? keyword,
        [FromQuery] int? warehouseId,
        [FromQuery] bool? lowStock,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var q = _db.Inventories
            .Include(i => i.Product)
            .Include(i => i.Warehouse)
            .AsNoTracking();

        if (warehouseId.HasValue)
            q = q.Where(i => i.WarehouseId == warehouseId.Value);

        if (!string.IsNullOrWhiteSpace(keyword))
            q = q.Where(i => i.Product!.Name.Contains(keyword) || i.Product!.Code.Contains(keyword));

        if (lowStock == true)
            q = q.Where(i => i.Product!.MinStock > 0 && i.Quantity < i.Product!.MinStock);

        var total = await q.CountAsync();
        var items = await q.OrderBy(i => i.Product!.Name)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { total, page, pageSize, items });
    }

    /// <summary>
    /// GET api/inventory/logs — transaction log with Product & Warehouse, optional productId / warehouseId / startDate / endDate
    /// </summary>
    [HttpGet("logs")]
    public async Task<IActionResult> GetLogs(
        [FromQuery] int? productId,
        [FromQuery] int? warehouseId,
        [FromQuery] string? keyword,
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var q = _db.InventoryLogs
            .Include(l => l.Product)
            .Include(l => l.Warehouse)
            .AsQueryable();

        if (productId.HasValue)
            q = q.Where(l => l.ProductId == productId.Value);

        if (warehouseId.HasValue)
            q = q.Where(l => l.WarehouseId == warehouseId.Value);

        if (!string.IsNullOrWhiteSpace(keyword))
            q = q.Where(l => l.Product!.Name.Contains(keyword) || l.Product!.Code.Contains(keyword));

        if (startDate.HasValue)
            q = q.Where(l => l.CreatedAt >= startDate.Value);

        if (endDate.HasValue)
            q = q.Where(l => l.CreatedAt <= endDate.Value);

        var total = await q.CountAsync();
        var items = await q.OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { total, page, pageSize, items });
    }

    /// <summary>
    /// POST api/inventory/transfer — move stock between warehouses
    /// </summary>
    [HttpPost("transfer")]
    public async Task<IActionResult> Transfer([FromBody] TransferRequest req)
    {
        if (req.FromWarehouseId == req.ToWarehouseId)
            return BadRequest(new { message = "源仓库和目标仓库不能相同" });

        if (req.Quantity <= 0)
            return BadRequest(new { message = "调拨数量必须大于0" });

        var warehouseIds = new[] { req.FromWarehouseId, req.ToWarehouseId };
        if (await _db.Warehouses.CountAsync(w => warehouseIds.Contains(w.Id)) < 2)
            return BadRequest(new { message = "源仓库或目标仓库不存在" });

        var sourceInv = await _db.Inventories
            .FirstOrDefaultAsync(i => i.ProductId == req.ProductId && i.WarehouseId == req.FromWarehouseId);

        if (sourceInv == null || sourceInv.Quantity < req.Quantity)
            return BadRequest(new { message = "源仓库库存不足" });

        using var tx = await _db.Database.BeginTransactionAsync();

        var destInv = await _db.Inventories
            .FirstOrDefaultAsync(i => i.ProductId == req.ProductId && i.WarehouseId == req.ToWarehouseId);

        if (destInv == null)
        {
            destInv = new Inventory { ProductId = req.ProductId, WarehouseId = req.ToWarehouseId, Quantity = 0 };
            _db.Inventories.Add(destInv);
            await _db.SaveChangesAsync();
        }

        var now = DateTime.UtcNow;

        _db.InventoryLogs.Add(new InventoryLog
        {
            ProductId = req.ProductId,
            WarehouseId = req.FromWarehouseId,
            OrderId = null,
            ChangeType = 1,
            QuantityBefore = sourceInv.Quantity,
            QuantityChange = req.Quantity,
            QuantityAfter = sourceInv.Quantity - req.Quantity,
            CreatedAt = now
        });

        _db.InventoryLogs.Add(new InventoryLog
        {
            ProductId = req.ProductId,
            WarehouseId = req.ToWarehouseId,
            OrderId = null,
            ChangeType = 0,
            QuantityBefore = destInv.Quantity,
            QuantityChange = req.Quantity,
            QuantityAfter = destInv.Quantity + req.Quantity,
            CreatedAt = now
        });

        sourceInv.Quantity -= req.Quantity;
        destInv.Quantity += req.Quantity;

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(new { message = "调拨成功" });
    }
}

public record TransferRequest(int ProductId, int FromWarehouseId, int ToWarehouseId, decimal Quantity);
