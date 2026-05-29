using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;
using JxcApi.Models;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class WarehousesController : ControllerBase
{
    private readonly AppDbContext _db;
    public WarehousesController(AppDbContext db) { _db = db; }

    [HttpGet]
    public async Task<List<Warehouse>> GetAll()
    {
        return await _db.Warehouses.OrderByDescending(w => w.Id).ToListAsync();
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var w = await _db.Warehouses.FindAsync(id);
        return w == null ? NotFound() : Ok(w);
    }

    [HttpPost]
    public async Task<IActionResult> Create(Warehouse w)
    {
        if (string.IsNullOrWhiteSpace(w.Name)) return BadRequest(new { message = "仓库名称不能为空" });
        _db.Warehouses.Add(w);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = w.Id }, w);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, Warehouse w)
    {
        var exist = await _db.Warehouses.FindAsync(id);
        if (exist == null) return NotFound();
        exist.Name = w.Name;
        exist.Address = w.Address;
        await _db.SaveChangesAsync();
        return Ok(exist);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var w = await _db.Warehouses.FindAsync(id);
        if (w == null) return NotFound();

        var hasInventory = await _db.Inventories.AnyAsync(i => i.WarehouseId == id);
        if (hasInventory)
            return BadRequest(new { message = "该仓库存在库存记录，无法删除。请先转移或清零库存。" });

        var hasOrders = await _db.Orders.AnyAsync(o => o.WarehouseId == id);
        if (hasOrders)
            return BadRequest(new { message = "该仓库存在关联订单，无法删除。" });

        _db.Warehouses.Remove(w);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
