using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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

    private static byte[]? s_logo;
    private static byte[]? s_stamp;

    private static void LoadAssets()
    {
        if (s_logo != null) return;
        var base_ = AppContext.BaseDirectory;
        var logoPath = Path.Combine(base_, "logo.png");
        var stampPath = Path.Combine(base_, "stamp.png");
        if (System.IO.File.Exists(logoPath)) s_logo = System.IO.File.ReadAllBytes(logoPath);
        if (System.IO.File.Exists(stampPath)) s_stamp = System.IO.File.ReadAllBytes(stampPath);
    }

    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    public ContractsController(AppDbContext db, IConfiguration config) { _db = db; _config = config; }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? keyword,
        [FromQuery] int? customerId,
        [FromQuery] int? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var q = _db.Contracts.Include(c => c.Template).Include(c => c.Customer).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
            q = q.Where(c => c.Code.Contains(keyword) || c.Customer!.Name.Contains(keyword));
        if (customerId.HasValue) q = q.Where(c => c.CustomerId == customerId.Value);
        if (status.HasValue) q = q.Where(c => c.Status == status.Value);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(c => c.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { total, page, pageSize, items });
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
        if (c.Status < 0 || c.Status > 3)
            return BadRequest(new { message = "合同状态无效，必须为0-3" });
        if (!await _db.Customers.AnyAsync(cu => cu.Id == c.CustomerId))
            return BadRequest(new { message = "客户不存在" });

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
        exist.Content = c.Content;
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

        if (c.Status == 1)
            return BadRequest(new { message = "执行中的合同不能删除" });

        var hasOrders = await _db.Orders.AnyAsync(o => o.ContractId == id);
        if (hasOrders)
            return BadRequest(new { message = "该合同已关联订单，不能删除" });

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

        LoadAssets();

        var products = JsonSerializer.Deserialize<List<ContractProduct>>(contract.Products) ?? new();
        var customer = contract.Customer;

        var companyName    = _config["Company:Name"]    ?? "公司名称";
        var companyAddress = _config["Company:Address"] ?? "";
        var companyPhone   = _config["Company:Phone"]   ?? "";
        var companyFax     = _config["Company:Fax"]     ?? "";
        var companyBank    = _config["Company:BankName"]    ?? "";
        var companyAccount = _config["Company:BankAccount"] ?? "";

        var title = contract.Type == 0 ? "销售合同" : "采购合同";
        var total = products.Sum(p => p.Amount);
        var totalChinese = NumToChinese(total);
        var signDate = (contract.SignDate ?? contract.CreatedAt).ToString("yyyy年M月d日");

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontFamily("SimSun").FontSize(10));

                // Header — Logo + Company name side by side
                page.Header().Column(h =>
                {
                    h.Item().Row(row =>
                    {
                        // Left: logo + spacer to push name to absolute center
                        if (s_logo != null)
                        {
                            row.ConstantItem(96).MaxHeight(96).Image(s_logo).FitArea();
                            row.RelativeItem().AlignCenter().AlignMiddle().Text(companyName)
                                .FontSize(20).Bold().FontFamily("Microsoft YaHei");
                            row.ConstantItem(96); // right spacer = left logo width
                        }
                        else
                        {
                            row.RelativeItem().AlignCenter().AlignMiddle().Text(companyName)
                                .FontSize(20).Bold().FontFamily("Microsoft YaHei");
                        }
                    });
                    h.Item().LineHorizontal(1).LineColor(Colors.Grey.Darken1);
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.CurrentPageNumber().FontSize(8);
                    t.Span(" / ").FontSize(8);
                    t.TotalPages().FontSize(8);
                });

                page.Content().Column(col =>
                {
                    // Title
                    col.Item().PaddingTop(8).AlignCenter().Text(title)
                        .FontSize(16).Bold().FontFamily("Microsoft YaHei");

                    // Party info
                    col.Item().PaddingTop(10).Row(row =>
                    {
                        row.RelativeItem().Column(c2 =>
                        {
                            c2.Item().Text($"甲方（订货方）：{customer?.Name ?? ""}").FontSize(10);
                        });
                        row.RelativeItem().Column(c2 =>
                        {
                            c2.Item().Text($"乙方（供货方）：{companyName}").FontSize(10);
                        });
                    });

                    col.Item().PaddingTop(4).Text($"合同日期：{signDate}").FontSize(10);

                    // Clause intro
                    col.Item().PaddingTop(8).Text(t =>
                    {
                        t.Span("　　甲、乙双方经过友好协商，在公平诚信、平等合作、互惠互利的基础上，根据《中华人民共和国合同法》及相关法律，");
                        t.Span(companyName).Bold();
                        t.Span("（以下简称乙方）与 ");
                        t.Span(customer?.Name ?? "").Bold();
                        t.Span("（以下简称甲方）就下列产品供应销售进行销售确认。");
                    });

                    // Product table
                    col.Item().PaddingTop(8).Text("一、按照合同标的、数量、价款如下").FontSize(10).Bold();
                    col.Item().PaddingTop(4).Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(24);
                            c.RelativeColumn(28);
                            c.RelativeColumn(20);
                            c.RelativeColumn(10);
                            c.RelativeColumn(12);
                            c.RelativeColumn(12);
                        });

                        t.Header(h =>
                        {
                            IContainer HC(IContainer c) => c.Border(0.5f).BorderColor(Colors.Black).Padding(3).AlignCenter().Background(Colors.Grey.Lighten3);
                            h.Cell().Element(HC).Text("序号").FontSize(9).Bold();
                            h.Cell().Element(HC).Text("产品名称").FontSize(9).Bold();
                            h.Cell().Element(HC).Text("规格型号").FontSize(9).Bold();
                            h.Cell().Element(HC).Text("数量").FontSize(9).Bold();
                            h.Cell().Element(HC).Text("单价").FontSize(9).Bold();
                            h.Cell().Element(HC).Text("总价").FontSize(9).Bold();
                        });

                        for (int i = 0; i < products.Count; i++)
                        {
                            var p = products[i];
                            var bg = i % 2 == 0 ? Colors.White : Colors.Grey.Lighten5;
                            IContainer DC(IContainer c) => c.Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3);
                            t.Cell().Element(DC).Background(bg).AlignCenter().Text((i + 1).ToString()).FontSize(9);
                            t.Cell().Element(DC).Background(bg).Text(p.Name).FontSize(9);
                            t.Cell().Element(DC).Background(bg).Text(p.Spec ?? "").FontSize(9);
                            t.Cell().Element(DC).Background(bg).AlignRight().Text(p.Quantity.ToString("G29")).FontSize(9);
                            t.Cell().Element(DC).Background(bg).AlignRight().Text(p.Price.ToString("F2")).FontSize(9);
                            t.Cell().Element(DC).Background(bg).AlignRight().Text(p.Amount.ToString("F2")).FontSize(9);
                        }
                    });

                    // Total
                    col.Item().PaddingTop(4).Row(row =>
                    {
                        row.RelativeItem().Column(c2 =>
                        {
                            c2.Item().Text($"应收款小写：{total:F2}").FontSize(10).Bold();
                            c2.Item().Text($"应收款大写：{totalChinese}").FontSize(10).Bold();
                        });
                    });

                    // Terms
                    col.Item().PaddingTop(10).Column(c2 =>
                    {
                        var terms = (contract.Content ?? "").Trim();
                        if (string.IsNullOrEmpty(terms))
                            terms = "1. 甲方订货时须提前3-7个工作日向乙方下采购订单，乙方收到采购订单后需签字盖章回传。\n2. 交货地点在甲方，运输方式快递或乙方送货，运费由乙方承担。\n3. 交货期限按双方《采购订单》约定时间执行。\n4. 如遇不可抗力的原因致使交货期延迟，乙方不承担违约责任。\n5. 货款结算：月结30天。\n6. 如有争议双方协商解决，协商不成可向当地司法机构提起诉讼。";
                        if (!string.IsNullOrEmpty(companyBank))
                            terms += $"\n7. 开户银行：{companyBank}；公司账户：{companyAccount}";
                        terms += "\n8. 质量保证：质保一年。";
                        foreach (var line in terms.Split('\n'))
                        {
                            var l = line.Trim();
                            if (!string.IsNullOrEmpty(l))
                                c2.Item().Text(l).FontSize(10);
                        }
                    });

                    // Signature
                    col.Item().PaddingTop(16).Row(row =>
                    {
                        // 甲方案字 + 印章
                        row.RelativeItem().Column(c2 =>
                        {
                            c2.Item().Text("甲方（订货方）：").FontSize(10).Bold();
                            c2.Item().Text(customer?.Name ?? "").FontSize(9);
                            c2.Item().Row(rr =>
                            {
                                rr.RelativeItem().Column(c3 =>
                                {
                                    c3.Item().Text("负责人签字：").FontSize(10).Bold();
                                    c3.Item().PaddingTop(8).Text("盖章：").FontSize(10).Bold();
                                });
                                if (s_stamp != null)
                                    rr.ConstantItem(150).MaxHeight(120).Image(s_stamp).FitArea();
                            });
                        });

                        // 乙方案字
                        row.RelativeItem().Column(c2 =>
                        {
                            c2.Item().Text("乙方（供货方）：").FontSize(10).Bold();
                            c2.Item().Text(companyName).FontSize(9);
                            c2.Item().PaddingTop(12).Text("负责人签字：").FontSize(10).Bold();
                            c2.Item().PaddingTop(8).Text("盖章：").FontSize(10).Bold();
                        });
                    });

                    // Address + Contact at bottom
                    if (!string.IsNullOrEmpty(companyAddress) || !string.IsNullOrEmpty(companyPhone))
                    {
                        col.Item().PaddingTop(8).LineHorizontal(1).LineColor(Colors.Grey.Darken1);
                        col.Item().PaddingTop(4).Row(row =>
                        {
                            if (!string.IsNullOrEmpty(companyAddress))
                                row.RelativeItem().Text($"地 址：{companyAddress}").FontSize(9);
                            if (!string.IsNullOrEmpty(companyPhone))
                                row.RelativeItem().AlignRight().Text($"电 话：{companyPhone}  传 真：{companyFax}").FontSize(9);
                        });
                    }
                });
            });
        });

        var stream = new MemoryStream();
        pdf.GeneratePdf(stream);
        stream.Position = 0;
        return File(stream, "application/pdf", $"{contract.Code}.pdf");
    }

    private static string NumToChinese(decimal amount)
    {
        if (amount == 0) return "零元整";
        var units = new[] { "", "拾", "佰", "仟", "万", "拾", "佰", "仟", "亿" };
        var digits = new[] { "零", "壹", "贰", "叁", "肆", "伍", "陆", "柒", "捌", "玖" };
        var sb = new StringBuilder();
        long yuan = (long)Math.Floor(amount);
        int fen = (int)Math.Round((amount - yuan) * 100);
        int jiao = fen / 10, fp = fen % 10;
        if (yuan > 0)
        {
            var s = yuan.ToString();
            for (int i = 0; i < s.Length; i++)
            {
                int d = s[i] - '0', pos = s.Length - 1 - i;
                if (d != 0) sb.Append(digits[d]).Append(units[pos]);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '零') sb.Append('零');
            }
            while (sb.Length > 0 && sb[sb.Length - 1] == '零') sb.Remove(sb.Length - 1, 1);
            sb.Append("元");
        }
        if (jiao == 0 && fp == 0) sb.Append("整");
        else { if (jiao > 0) sb.Append(digits[jiao]).Append("角"); if (fp > 0) sb.Append(digits[fp]).Append("分"); }
        return sb.ToString();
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
