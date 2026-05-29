using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;
using JxcApi.Models;

namespace JxcApi.Controllers;

[ApiController, Route("api/stock-checks")]
public class StockChecksController : ControllerBase
{
    private readonly AppDbContext _db;
    public StockChecksController(AppDbContext db) { _db = db; }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        var q = _db.StockChecks
            .Include(s => s.Warehouse)
            .Include(s => s.Creator)
            .AsQueryable();

        var total = await q.CountAsync();
        var items = await q.OrderByDescending(s => s.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { total, page, pageSize, items });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var sc = await _db.StockChecks
            .Include(s => s.Warehouse)
            .Include(s => s.Creator)
            .Include(s => s.Items)!
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(s => s.Id == id);
        return sc == null ? NotFound() : Ok(sc);
    }

    private int GetUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return claim != null && int.TryParse(claim, out var id) ? id : 0;
    }

    [HttpPost]
    public async Task<IActionResult> Create(StockCheckCreateRequest req)
    {
        var userId = GetUserId();

        var stockCheck = new StockCheck
        {
            Code = await GenerateCode(_db),
            WarehouseId = req.WarehouseId,
            Status = 0,
            CreatedBy = userId,
            CreatedAt = DateTime.UtcNow,
            Items = new List<StockCheckItem>()
        };

        var inventories = await _db.Inventories
            .Where(i => i.WarehouseId == req.WarehouseId)
            .ToListAsync();

        foreach (var inv in inventories)
        {
            stockCheck.Items.Add(new StockCheckItem
            {
                ProductId = inv.ProductId,
                BookQuantity = inv.Quantity,
                ActualQuantity = 0,
                Difference = 0
            });
        }

        _db.StockChecks.Add(stockCheck);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = stockCheck.Id }, stockCheck);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, StockCheckUpdateRequest req)
    {
        var stockCheck = await _db.StockChecks
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (stockCheck == null) return NotFound();
        if (stockCheck.Status != 0) return BadRequest(new { message = "只有进行中的盘点可更新" });

        foreach (var itemReq in req.Items)
        {
            var item = stockCheck.Items.FirstOrDefault(i => i.Id == itemReq.Id);
            if (item != null)
            {
                item.ActualQuantity = itemReq.ActualQuantity;
                item.Difference = itemReq.ActualQuantity - item.BookQuantity;
            }
        }

        stockCheck.Status = 1;
        stockCheck.CompletedAt = DateTime.UtcNow;

        // Adjust inventory to match actual counts — only for items that were explicitly counted
        var updatedItemIds = req.Items.Select(i => i.Id).ToHashSet();
        foreach (var item in stockCheck.Items.Where(i => updatedItemIds.Contains(i.Id)))
        {
            if (item.Difference == 0) continue;

            var inv = await _db.Inventories
                .FirstOrDefaultAsync(i => i.ProductId == item.ProductId && i.WarehouseId == stockCheck.WarehouseId);
            if (inv == null) continue;

            _db.InventoryLogs.Add(new InventoryLog
            {
                ProductId = item.ProductId,
                WarehouseId = stockCheck.WarehouseId,
                OrderId = null,
                ChangeType = 2, // adjustment
                QuantityBefore = inv.Quantity,
                QuantityChange = item.Difference,
                QuantityAfter = inv.Quantity + item.Difference,
                CreatedAt = DateTime.UtcNow
            });
            inv.Quantity += item.Difference;
        }

        await _db.SaveChangesAsync();
        return Ok(stockCheck);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var stockCheck = await _db.StockChecks.FindAsync(id);
        if (stockCheck == null) return NotFound();
        if (stockCheck.Status != 0) return BadRequest(new { message = "只有进行中的盘点可删除" });

        _db.StockChecks.Remove(stockCheck);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private static async Task<string> GenerateCode(AppDbContext db)
    {
        var today = DateTime.UtcNow.ToString("yyyyMMdd");
        var prefix = "PD" + today;
        var max = await db.StockChecks
            .Where(s => s.Code.StartsWith(prefix))
            .OrderByDescending(s => s.Code)
            .Select(s => s.Code)
            .FirstOrDefaultAsync();
        if (max == null) return $"{prefix}001";
        if (!int.TryParse(max.Length > prefix.Length ? max[prefix.Length..] : "0", out int lastSeq))
            lastSeq = 0;
        var seq = lastSeq + 1;
        return prefix + seq.ToString("D3");
    }
}

public class StockCheckCreateRequest
{
    public int WarehouseId { get; set; }
}

public class StockCheckUpdateRequest
{
    public List<StockCheckItemUpdateRequest> Items { get; set; } = new();
}

public class StockCheckItemUpdateRequest
{
    public int Id { get; set; }
    public decimal ActualQuantity { get; set; }
}
