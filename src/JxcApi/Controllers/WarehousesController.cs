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
    public async Task<Warehouse> Create(Warehouse w)
    {
        _db.Warehouses.Add(w);
        await _db.SaveChangesAsync();
        return w;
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
        _db.Warehouses.Remove(w);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
