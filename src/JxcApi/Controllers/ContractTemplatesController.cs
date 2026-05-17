using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;
using JxcApi.Models;

namespace JxcApi.Controllers;

[ApiController, Route("api/contract-templates")]
public class ContractTemplatesController : ControllerBase
{
    private readonly AppDbContext _db;
    public ContractTemplatesController(AppDbContext db) { _db = db; }

    [HttpGet]
    public async Task<List<ContractTemplate>> GetAll()
    {
        return await _db.ContractTemplates.OrderByDescending(t => t.Id).ToListAsync();
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var t = await _db.ContractTemplates.FindAsync(id);
        return t == null ? NotFound() : Ok(t);
    }

    [HttpPost]
    public async Task<ContractTemplate> Create(ContractTemplate t)
    {
        _db.ContractTemplates.Add(t);
        await _db.SaveChangesAsync();
        return t;
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, ContractTemplate t)
    {
        var exist = await _db.ContractTemplates.FindAsync(id);
        if (exist == null) return NotFound();
        exist.Name = t.Name;
        exist.Type = t.Type;
        exist.Content = t.Content;
        exist.IsActive = t.IsActive;
        await _db.SaveChangesAsync();
        return Ok(exist);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var t = await _db.ContractTemplates.FindAsync(id);
        if (t == null) return NotFound();
        _db.ContractTemplates.Remove(t);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
