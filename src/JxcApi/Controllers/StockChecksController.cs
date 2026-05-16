using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;
using JxcApi.Models;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class StockChecksController : ControllerBase
{
    private readonly AppDbContext _db;
    public StockChecksController(AppDbContext db) { _db = db; }

    [HttpGet]
    public async Task<List<StockCheck>> GetAll()
    {
        return await _db.StockChecks
            .Include(s => s.Warehouse)
            .Include(s => s.Creator)
            .OrderByDescending(s => s.Id)
            .ToListAsync();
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

    [HttpPost]
    public async Task<IActionResult> Create(StockCheckCreateRequest req)
    {
        var stockCheck = new StockCheck
        {
            Code = await GenerateCode(_db),
            WarehouseId = req.WarehouseId,
            Status = 0,
            CreatedBy = 0,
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
        if (stockCheck.Status != 0) return BadRequest("Only in-progress stock checks can be updated");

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

        await _db.SaveChangesAsync();
        return Ok(stockCheck);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var stockCheck = await _db.StockChecks.FindAsync(id);
        if (stockCheck == null) return NotFound();
        if (stockCheck.Status != 0) return BadRequest("Only in-progress stock checks can be deleted");

        _db.StockChecks.Remove(stockCheck);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private static async Task<string> GenerateCode(AppDbContext db)
    {
        var today = DateTime.UtcNow.ToString("yyyyMMdd");
        var prefix = "PD" + today;
        var maxCode = await db.StockChecks
            .Where(s => s.Code.StartsWith(prefix))
            .OrderByDescending(s => s.Code)
            .Select(s => s.Code)
            .FirstOrDefaultAsync();
        if (maxCode == null) return $"{prefix}001";
        var seq = int.Parse(maxCode.Substring(10)) + 1;
        return $"{prefix}{seq:D3}";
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
