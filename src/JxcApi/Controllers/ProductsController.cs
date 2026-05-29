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
    public async Task<IActionResult> GetAll(
        string? keyword, int? categoryId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        var q = _db.Products.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
            q = q.Where(p => p.Name.Contains(keyword) || p.Code.Contains(keyword));
        if (categoryId.HasValue)
            q = q.Where(p => p.CategoryId == categoryId);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(p => p.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { total, page, pageSize, items });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var p = await _db.Products.FindAsync(id);
        return p == null ? NotFound() : Ok(p);
    }

    [HttpPost]
    public async Task<IActionResult> Create(Product p)
    {
        if (string.IsNullOrWhiteSpace(p.Code))
            p.Code = "SP" + DateTime.UtcNow.Ticks.ToString()[^6..];
        if (string.IsNullOrWhiteSpace(p.Name))
            p.Name = "新商品";

        while (await _db.Products.AnyAsync(pr => pr.Code == p.Code))
            p.Code = p.Code + "_";

        p.CreatedAt = DateTime.UtcNow;
        _db.Products.Add(p);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = p.Id }, p);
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

        var hasInventory = await _db.Inventories.AnyAsync(i => i.ProductId == id);
        if (hasInventory)
            return BadRequest(new { message = "该商品存在库存记录，无法删除。请先清零库存。" });

        var hasOrderItems = await _db.OrderItems.AnyAsync(i => i.ProductId == id);
        if (hasOrderItems)
            return BadRequest(new { message = "该商品已被订单引用，无法删除。" });

        _db.Products.Remove(p);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
