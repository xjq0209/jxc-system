using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;
using JxcApi.Models;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly AppDbContext _db;
    public ProductsController(AppDbContext db) { _db = db; }

    [HttpGet]
    public async Task<List<Product>> GetAll(string? keyword, int? categoryId)
    {
        var q = _db.Products.AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
            q = q.Where(p => p.Name.Contains(keyword) || p.Code.Contains(keyword));
        if (categoryId.HasValue)
            q = q.Where(p => p.CategoryId == categoryId);
        return await q.OrderByDescending(p => p.Id).ToListAsync();
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var p = await _db.Products.FindAsync(id);
        return p == null ? NotFound() : Ok(p);
    }

    [HttpPost]
    public async Task<Product> Create(Product p)
    {
        p.CreatedAt = DateTime.UtcNow;
        _db.Products.Add(p);
        await _db.SaveChangesAsync();
        return p;
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, Product p)
    {
        var exist = await _db.Products.FindAsync(id);
        if (exist == null) return NotFound();

        exist.Code = p.Code; exist.Name = p.Name; exist.CategoryId = p.CategoryId;
        exist.Spec = p.Spec; exist.Unit = p.Unit; exist.Barcode = p.Barcode;
        exist.PurchasePrice = p.PurchasePrice; exist.SalePrice = p.SalePrice;
        exist.MinStock = p.MinStock; exist.MaxStock = p.MaxStock;

        await _db.SaveChangesAsync();
        return Ok(exist);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await _db.Products.FindAsync(id);
        if (p == null) return NotFound();
        _db.Products.Remove(p);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
