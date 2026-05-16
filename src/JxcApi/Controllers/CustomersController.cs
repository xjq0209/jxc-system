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
    public async Task<List<Customer>> GetAll(string? keyword, int? type)
    {
        var q = _db.Customers.AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
            q = q.Where(c => c.Name.Contains(keyword) || c.Code.Contains(keyword));
        if (type.HasValue)
            q = q.Where(c => c.Type == type);
        return await q.OrderByDescending(c => c.Id).ToListAsync();
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var c = await _db.Customers.FindAsync(id);
        return c == null ? NotFound() : Ok(c);
    }

    [HttpPost]
    public async Task<Customer> Create(Customer c)
    {
        _db.Customers.Add(c);
        await _db.SaveChangesAsync();
        return c;
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, Customer c)
    {
        var exist = await _db.Customers.FindAsync(id);
        if (exist == null) return NotFound();
        exist.Type = c.Type; exist.Code = c.Code; exist.Name = c.Name;
        exist.TaxNo = c.TaxNo; exist.Contact = c.Contact; exist.Phone = c.Phone;
        exist.Address = c.Address; exist.BankName = c.BankName; exist.BankAccount = c.BankAccount;
        await _db.SaveChangesAsync();
        return Ok(exist);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await _db.Customers.FindAsync(id);
        if (c == null) return NotFound();
        _db.Customers.Remove(c);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
