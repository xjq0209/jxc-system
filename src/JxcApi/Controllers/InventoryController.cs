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
    public async Task<List<Inventory>> GetAll(
        [FromQuery] string? keyword,
        [FromQuery] int? warehouseId,
        [FromQuery] bool? lowStock)
    {
        var q = _db.Inventories
            .Include(i => i.Product)
            .Include(i => i.Warehouse)
            .AsQueryable();

        if (warehouseId.HasValue)
            q = q.Where(i => i.WarehouseId == warehouseId.Value);

        if (!string.IsNullOrWhiteSpace(keyword))
            q = q.Where(i => i.Product!.Name.Contains(keyword) || i.Product!.Code.Contains(keyword));

        if (lowStock == true)
            q = q.Where(i => i.Product!.MinStock > 0 && i.Quantity < i.Product!.MinStock);

        return await q.OrderBy(i => i.Product!.Name).ToListAsync();
    }

    /// <summary>
    /// GET api/inventory/logs — transaction log with Product & Warehouse, optional productId / warehouseId / startDate / endDate
    /// </summary>
    [HttpGet("logs")]
    public async Task<List<InventoryLog>> GetLogs(
        [FromQuery] int? productId,
        [FromQuery] int? warehouseId,
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate)
    {
        var q = _db.InventoryLogs
            .Include(l => l.Product)
            .Include(l => l.Warehouse)
            .AsQueryable();

        if (productId.HasValue)
            q = q.Where(l => l.ProductId == productId.Value);

        if (warehouseId.HasValue)
            q = q.Where(l => l.WarehouseId == warehouseId.Value);

        if (startDate.HasValue)
            q = q.Where(l => l.CreatedAt >= startDate.Value);

        if (endDate.HasValue)
            q = q.Where(l => l.CreatedAt <= endDate.Value);

        return await q.OrderByDescending(l => l.CreatedAt).ToListAsync();
    }

    /// <summary>
    /// POST api/inventory/transfer — move stock between warehouses
    /// </summary>
    [HttpPost("transfer")]
    public async Task<IActionResult> Transfer([FromBody] TransferRequest req)
    {
        if (req.FromWarehouseId == req.ToWarehouseId)
            return BadRequest(new { message = "Source and destination warehouses must differ" });

        // 1. Check source inventory exists and has enough quantity
        var sourceInv = await _db.Inventories
            .FirstOrDefaultAsync(i => i.ProductId == req.ProductId && i.WarehouseId == req.FromWarehouseId);

        if (sourceInv == null || sourceInv.Quantity < req.Quantity)
            return BadRequest(new { message = "Insufficient stock in source warehouse" });

        // 2. Ensure destination inventory exists (create if needed)
        var destInv = await _db.Inventories
            .FirstOrDefaultAsync(i => i.ProductId == req.ProductId && i.WarehouseId == req.ToWarehouseId);

        if (destInv == null)
        {
            destInv = new Inventory
            {
                ProductId = req.ProductId,
                WarehouseId = req.ToWarehouseId,
                Quantity = 0
            };
            _db.Inventories.Add(destInv);
            await _db.SaveChangesAsync();
        }

        // 3. Create two InventoryLog entries
        var now = DateTime.UtcNow;

        var outLog = new InventoryLog
        {
            ProductId = req.ProductId,
            WarehouseId = req.FromWarehouseId,
            OrderId = 0,
            ChangeType = 1, // out
            QuantityBefore = sourceInv.Quantity,
            QuantityChange = req.Quantity,
            QuantityAfter = sourceInv.Quantity - req.Quantity,
            CreatedAt = now
        };

        var inLog = new InventoryLog
        {
            ProductId = req.ProductId,
            WarehouseId = req.ToWarehouseId,
            OrderId = 0,
            ChangeType = 0, // in
            QuantityBefore = destInv.Quantity,
            QuantityChange = req.Quantity,
            QuantityAfter = destInv.Quantity + req.Quantity,
            CreatedAt = now
        };

        _db.InventoryLogs.Add(outLog);
        _db.InventoryLogs.Add(inLog);

        // 4. Update both inventory quantities
        sourceInv.Quantity -= req.Quantity;
        destInv.Quantity += req.Quantity;

        // 5. Save
        await _db.SaveChangesAsync();

        return Ok(new { message = "Transfer completed successfully" });
    }
}

public record TransferRequest(int ProductId, int FromWarehouseId, int ToWarehouseId, decimal Quantity);
