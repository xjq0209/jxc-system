using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;
using JxcApi.Models;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class CustomersController : ControllerBase
{
    private readonly AppDbContext _db;
    public CustomersController(AppDbContext db) { _db = db; }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        string? keyword, int? type,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        var q = _db.Customers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
            q = q.Where(c => c.Name.Contains(keyword) || c.Code.Contains(keyword));
        if (type.HasValue)
            q = q.Where(c => c.Type == type);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(c => c.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { total, page, pageSize, items });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var c = await _db.Customers.FindAsync(id);
        return c == null ? NotFound() : Ok(c);
    }

    private IActionResult? ValidateCustomer(Customer c)
    {
        if (string.IsNullOrWhiteSpace(c.Name)) return BadRequest(new { message = "名称不能为空" });
        if (string.IsNullOrWhiteSpace(c.Code)) return BadRequest(new { message = "编码不能为空" });
        if (c.Type < 0 || c.Type > 1) return BadRequest(new { message = "类型无效，必须为0(客户)或1(供应商)" });
        if (c.Name.Length > 200) return BadRequest(new { message = "名称不能超过200个字符" });
        if (c.Code.Length > 50) return BadRequest(new { message = "编码不能超过50个字符" });
        return null;
    }

    [HttpPost]
    public async Task<IActionResult> Create(Customer c)
    {
        if (string.IsNullOrWhiteSpace(c.Code))
            c.Code = "C" + DateTime.UtcNow.Ticks.ToString()[^6..];
        if (string.IsNullOrWhiteSpace(c.Name))
            c.Name = c.Type == 1 ? "新供应商" : "新客户";

        if (c.Type < 0 || c.Type > 1)
            c.Type = 0;

        while (await _db.Customers.AnyAsync(cu => cu.Code == c.Code))
            c.Code = c.Code + "_";

        _db.Customers.Add(c);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = c.Id }, c);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, Customer c)
    {
        var exist = await _db.Customers.FindAsync(id);
        if (exist == null) return NotFound();

        exist.Type = c.Type;
        exist.Code = c.Code; exist.Name = c.Name;
        exist.TaxNo = c.TaxNo ?? ""; exist.Contact = c.Contact ?? "";
        exist.Phone = c.Phone ?? ""; exist.Address = c.Address ?? "";
        exist.BankName = c.BankName ?? ""; exist.BankAccount = c.BankAccount ?? "";
        await _db.SaveChangesAsync();
        return Ok(exist);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await _db.Customers.FindAsync(id);
        if (c == null) return NotFound();

        var hasOrders = await _db.Orders.AnyAsync(o => o.CustomerId == id);
        if (hasOrders)
            return BadRequest(new { message = "该客户/供应商存在关联订单，无法删除。" });

        var hasContracts = await _db.Contracts.AnyAsync(c2 => c2.CustomerId == id);
        if (hasContracts)
            return BadRequest(new { message = "该客户/供应商存在关联合同，无法删除。" });

        _db.Customers.Remove(c);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}