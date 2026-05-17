using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using JxcApi.Data;
using JxcApi.Models;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class ContractsController : ControllerBase
{
    static ContractsController()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private readonly AppDbContext _db;
    public ContractsController(AppDbContext db) { _db = db; }

    [HttpGet]
    public async Task<List<Contract>> GetAll()
    {
        return await _db.Contracts
            .Include(c => c.Template)
            .Include(c => c.Customer)
            .OrderByDescending(c => c.Id)
            .ToListAsync();
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var c = await _db.Contracts
            .Include(c => c.Template)
            .Include(c => c.Customer)
            .FirstOrDefaultAsync(c => c.Id == id);
        return c == null ? NotFound() : Ok(c);
    }

    [HttpPost]
    public async Task<IActionResult> Create(Contract c)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        c.CreatedBy = userIdClaim != null ? int.Parse(userIdClaim) : 1;
        c.Code = await GenerateCode(_db);
        c.CreatedAt = DateTime.UtcNow;
        _db.Contracts.Add(c);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = c.Id }, c);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, Contract c)
    {
        var exist = await _db.Contracts.FindAsync(id);
        if (exist == null) return NotFound();
        exist.TemplateId = c.TemplateId;
        exist.Type = c.Type;
        exist.CustomerId = c.CustomerId;
        exist.Products = c.Products;
        exist.TotalAmount = c.TotalAmount;
        exist.Status = c.Status;
        exist.SignDate = c.SignDate;
        exist.StartDate = c.StartDate;
        exist.EndDate = c.EndDate;
        await _db.SaveChangesAsync();
        return Ok(exist);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await _db.Contracts.FindAsync(id);
        if (c == null) return NotFound();
        _db.Contracts.Remove(c);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("{id}/pdf")]
    public async Task<IActionResult> GeneratePdf(int id)
    {
        var contract = await _db.Contracts
            .Include(c => c.Template)
            .Include(c => c.Customer)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (contract == null) return NotFound();

        var products = JsonSerializer.Deserialize<List<ContractProduct>>(contract.Products) ?? new();

        var content = contract.Template!.Content
            .Replace("{{CustomerName}}", contract.Customer!.Name)
            .Replace("{{CustomerTaxNo}}", contract.Customer.TaxNo)
            .Replace("{{CustomerAddress}}", contract.Customer.Address)
            .Replace("{{CustomerContact}}", contract.Customer.Contact)
            .Replace("{{CustomerPhone}}", contract.Customer.Phone)
            .Replace("{{BankName}}", contract.Customer.BankName)
            .Replace("{{BankAccount}}", contract.Customer.BankAccount)
            .Replace("{{ContractCode}}", contract.Code)
            .Replace("{{SignDate}}", contract.SignDate?.ToString("yyyy-MM-dd") ?? "")
            .Replace("{{StartDate}}", contract.StartDate?.ToString("yyyy-MM-dd") ?? "")
            .Replace("{{EndDate}}", contract.EndDate?.ToString("yyyy-MM-dd") ?? "")
            .Replace("{{TotalAmount}}", contract.TotalAmount.ToString("F2"))
            .Replace("{{ProductTable}}", BuildProductTable(products));

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontFamily("SimSun").FontSize(12));

                page.Content().Column(col =>
                {
                    var lines = content.Split('\n');
                    foreach (var line in lines)
                    {
                        col.Item().Text(line.TrimEnd('\r'));
                    }
                });
            });
        });

        var stream = new MemoryStream();
        pdf.GeneratePdf(stream);
        stream.Position = 0;
        return File(stream, "application/pdf", $"{contract.Code}.pdf");
    }

    private static async Task<string> GenerateCode(AppDbContext db)
    {
        var today = DateTime.UtcNow.ToString("yyyyMMdd");
        var prefix = $"HT{today}";
        var maxCode = await db.Contracts
            .Where(c => c.Code.StartsWith(prefix))
            .OrderByDescending(c => c.Code)
            .Select(c => c.Code)
            .FirstOrDefaultAsync();
        if (maxCode == null) return $"{prefix}001";
        var seq = int.Parse(maxCode.Substring(10)) + 1;
        return $"{prefix}{seq:D3}";
    }

    private static string BuildProductTable(List<ContractProduct> products)
    {
        var sb = new StringBuilder();
        foreach (var p in products)
        {
            sb.AppendLine($"{p.Name} | {p.Spec} | {p.Quantity} | {p.Price:F2} | {p.Amount:F2}");
        }
        return sb.ToString();
    }
}

public class ContractProduct
{
    public string Name { get; set; } = "";
    public string Spec { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Amount { get; set; }
}
