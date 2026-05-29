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
    public async Task<List<ContractTemplate>> GetAll(string? keyword)
    {
        var q = _db.ContractTemplates.AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
            q = q.Where(t => t.Name.Contains(keyword));

        return await q.OrderByDescending(t => t.Id).ToListAsync();
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var t = await _db.ContractTemplates.FindAsync(id);
        return t == null ? NotFound() : Ok(t);
    }

    private IActionResult? ValidateTemplate(ContractTemplate t)
    {
        if (string.IsNullOrWhiteSpace(t.Name)) return BadRequest(new { message = "模板名称不能为空" });
        if (t.Name.Length > 100) return BadRequest(new { message = "模板名称不能超过100个字符" });
        if (string.IsNullOrWhiteSpace(t.Content)) return BadRequest(new { message = "模板内容不能为空" });
        return null;
    }

    [HttpPost]
    public async Task<IActionResult> Create(ContractTemplate t)
    {
        if (ValidateTemplate(t) is { } err) return err;

        _db.ContractTemplates.Add(t);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = t.Id }, t);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, ContractTemplate t)
    {
        var exist = await _db.ContractTemplates.FindAsync(id);
        if (exist == null) return NotFound();

        if (ValidateTemplate(t) is { } err) return err;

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

        var hasContracts = await _db.Contracts.AnyAsync(c => c.TemplateId == id);
        if (hasContracts)
            return BadRequest(new { message = "该模板已被合同引用，无法删除。" });

        _db.ContractTemplates.Remove(t);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}