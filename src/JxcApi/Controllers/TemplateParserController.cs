using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using JxcApi.Data;

namespace JxcApi.Controllers;

[ApiController, Route("api/templates")]
public class TemplateParserController : ControllerBase
{
    private readonly AppDbContext _db;
    public TemplateParserController(AppDbContext db) { _db = db; }

    // ===== WORD TEMPLATES =====

    /// <summary>
    /// POST api/templates/parse-word — Upload .docx, return found {{variables}}
    /// </summary>
    [HttpPost("parse-word")]
    public async Task<IActionResult> ParseWord(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "请上传文件" });

        var variables = new List<string>();
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        stream.Position = 0;

        using var doc = WordprocessingDocument.Open(stream, false);
        var body = doc.MainDocumentPart?.Document.Body;
        if (body == null) return BadRequest(new { message = "无法读取文档" });

        // Extract all text from paragraphs
        foreach (var para in body.Elements<Paragraph>())
        {
            var text = para.InnerText;
            ExtractVariables(text, variables);
        }

        // Extract from tables
        foreach (var table in body.Elements<Table>())
        {
            foreach (var row in table.Elements<TableRow>())
            {
                foreach (var cell in row.Elements<TableCell>())
                {
                    ExtractVariables(cell.InnerText, variables);
                }
            }
        }

        // Deduplicate
        var unique = variables.Distinct().ToList();

        // Suggest data sources for each variable
        var suggestions = unique.Select(v => new
        {
            Variable = v,
            SuggestedSource = MatchVariableToSource(v)
        }).ToList();

        return Ok(new { variables = unique, suggestions, count = unique.Count });
    }

    /// <summary>
    /// POST api/templates/fill-word — Upload .docx + data mappings → return filled .docx
    /// Body: { "customerId": 1, "contractId": 2, ... } — auto-fills all known variables
    /// </summary>
    [HttpPost("fill-word")]
    public async Task<IActionResult> FillWord(IFormFile file, [FromQuery] int? customerId, [FromQuery] int? contractId, [FromQuery] int? orderId)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "请上传文件" });

        // Build replacement dictionary from DB
        var replacements = new Dictionary<string, string>();

        // Current date
        replacements["{{Date}}"] = DateTime.Now.ToString("yyyy-MM-dd");
        replacements["{{Year}}"] = DateTime.Now.Year.ToString();
        replacements["{{Month}}"] = DateTime.Now.Month.ToString();
        replacements["{{Day}}"] = DateTime.Now.Day.ToString();

        // Customer data
        if (customerId.HasValue)
        {
            var c = await _db.Customers.FindAsync(customerId.Value);
            if (c != null)
            {
                replacements["{{CustomerName}}"] = c.Name;
                replacements["{{CustomerTaxNo}}"] = c.TaxNo;
                replacements["{{CustomerAddress}}"] = c.Address;
                replacements["{{CustomerContact}}"] = c.Contact;
                replacements["{{CustomerPhone}}"] = c.Phone;
                replacements["{{BankName}}"] = c.BankName;
                replacements["{{BankAccount}}"] = c.BankAccount;
            }
        }

        // Contract data
        if (contractId.HasValue)
        {
            var ct = await _db.Contracts
                .Include(c => c.Customer)
                .FirstOrDefaultAsync(c => c.Id == contractId.Value);
            if (ct != null)
            {
                replacements["{{ContractCode}}"] = ct.Code;
                replacements["{{ContractAmount}}"] = ct.TotalAmount.ToString("F2");
                replacements["{{SignDate}}"] = ct.SignDate?.ToString("yyyy-MM-dd") ?? "";
                replacements["{{StartDate}}"] = ct.StartDate?.ToString("yyyy-MM-dd") ?? "";
                replacements["{{EndDate}}"] = ct.EndDate?.ToString("yyyy-MM-dd") ?? "";
                if (ct.Customer != null)
                {
                    replacements["{{CustomerName}}"] = ct.Customer.Name;
                    replacements["{{CustomerTaxNo}}"] = ct.Customer.TaxNo;
                    replacements["{{CustomerAddress}}"] = ct.Customer.Address;
                    replacements["{{CustomerContact}}"] = ct.Customer.Contact;
                    replacements["{{CustomerPhone}}"] = ct.Customer.Phone;
                }
            }
        }

        // Order data
        if (orderId.HasValue)
        {
            var order = await _db.Orders
                .Include(o => o.Customer)
                .Include(o => o.Items).ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(o => o.Id == orderId.Value);
            if (order != null)
            {
                replacements["{{OrderCode}}"] = order.Code;
                replacements["{{OrderDate}}"] = order.CreatedAt.ToString("yyyy-MM-dd");
                replacements["{{OrderAmount}}"] = order.TotalAmount.ToString("F2");
                if (order.Customer != null)
                {
                    replacements["{{CustomerName}}"] = order.Customer.Name;
                }
                // Build product table
                var sb = new System.Text.StringBuilder();
                foreach (var item in order.Items)
                {
                    sb.AppendLine($"{item.Product?.Name ?? ""}\t{item.Product?.Spec ?? ""}\t{item.Quantity}\t{item.Price:F2}\t{item.Amount:F2}");
                }
                replacements["{{ProductTable}}"] = sb.ToString();
            }
        }

        // Process Word document
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        stream.Position = 0;

        using var doc = WordprocessingDocument.Open(stream, true);
        var body = doc.MainDocumentPart?.Document.Body;
        if (body == null) return BadRequest(new { message = "无法读取文档" });

        // Replace in paragraphs
        foreach (var para in body.Elements<Paragraph>())
        {
            ReplaceInParagraph(para, replacements);
        }

        // Replace in tables
        foreach (var table in body.Elements<Table>())
        {
            foreach (var row in table.Elements<TableRow>())
            {
                foreach (var cell in row.Elements<TableCell>())
                {
                    foreach (var para in cell.Elements<Paragraph>())
                    {
                        ReplaceInParagraph(para, replacements);
                    }
                }
            }
        }

        doc.Save();

        stream.Position = 0;
        var outputName = Path.GetFileNameWithoutExtension(file.FileName) + "_filled" + Path.GetExtension(file.FileName);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            outputName);
    }

    // ===== EXCEL TEMPLATES =====

    /// <summary>
    /// POST api/templates/parse-excel — Upload .xlsx, return headers and structure
    /// </summary>
    [HttpPost("parse-excel")]
    public async Task<IActionResult> ParseExcel(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "请上传文件" });

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);

        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        using var package = new ExcelPackage(stream);

        var sheets = new List<object>();
        foreach (var sheet in package.Workbook.Worksheets)
        {
            var headers = new List<string>();
            for (int col = 1; col <= sheet.Dimension?.End.Column; col++)
            {
                var header = sheet.Cells[1, col].Text;
                if (!string.IsNullOrWhiteSpace(header))
                    headers.Add(header);
            }
            sheets.Add(new
            {
                sheetName = sheet.Name,
                rowCount = sheet.Dimension?.End.Row ?? 0,
                headers,
                suggestedSource = MapHeadersToSource(headers)
            });
        }

        return Ok(new { sheets, count = sheets.Count });
    }

    /// <summary>
    /// POST api/templates/fill-excel — Upload .xlsx template + data → return filled .xlsx
    /// </summary>
    [HttpPost("fill-excel")]
    public async Task<IActionResult> FillExcel(IFormFile file, [FromQuery] string? dataSource)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "请上传文件" });

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);

        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        using var package = new ExcelPackage(stream);

        var sheet = package.Workbook.Worksheets[0];

        // Determine data source from headers
        var headers = new List<string>();
        for (int col = 1; col <= (sheet.Dimension?.End.Column ?? 10); col++)
        {
            var h = sheet.Cells[1, col].Text.Trim();
            if (!string.IsNullOrWhiteSpace(h)) headers.Add(h);
        }

        // Fetch data based on headers
        var data = await GetDataForHeaders(headers, dataSource);

        // Fill data starting from row 2
        for (int i = 0; i < data.Count; i++)
        {
            var row = data[i];
            var props = row.GetType().GetProperties();
            for (int j = 0; j < headers.Count; j++)
            {
                var prop = props.FirstOrDefault(p =>
                    string.Equals(p.Name, headers[j], StringComparison.OrdinalIgnoreCase));
                if (prop != null)
                {
                    sheet.Cells[i + 2, j + 1].Value = prop.GetValue(row);
                }
            }
        }

        // Apply styling
        using var headerRange = sheet.Cells[1, 1, 1, headers.Count];
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
        headerRange.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);

        var output = new MemoryStream();
        package.SaveAs(output);
        output.Position = 0;

        var outputName = Path.GetFileNameWithoutExtension(file.FileName) + "_filled.xlsx";
        return File(output.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            outputName);
    }

    // ===== HELPERS =====

    private static void ExtractVariables(string text, List<string> variables)
    {
        var matches = Regex.Matches(text, @"\{\{(\w+)\}\}");
        foreach (Match m in matches)
        {
            variables.Add(m.Groups[1].Value);
        }
    }

    private static string MatchVariableToSource(string variable)
    {
        return variable switch
        {
            "CustomerName" or "CustomerTaxNo" or "CustomerAddress" or "CustomerContact" or
            "CustomerPhone" or "BankName" or "BankAccount" => "客户/供应商",
            "ProductName" or "ProductCode" or "ProductSpec" or "ProductUnit" or
            "ProductPrice" or "ProductTable" => "商品",
            "OrderCode" or "OrderDate" or "OrderAmount" => "订单",
            "ContractCode" or "ContractAmount" or "SignDate" or "StartDate" or "EndDate" => "合同",
            "Date" or "Year" or "Month" or "Day" => "系统日期",
            _ => "手动输入"
        };
    }

    private static string MapHeadersToSource(List<string> headers)
    {
        var h = string.Join(",", headers.Select(x => x.ToLower()));
        if (h.Contains("code") && h.Contains("name") && h.Contains("price")) return "商品";
        if (h.Contains("customername") || h.Contains("客户")) return "客户/供应商";
        if (h.Contains("ordercode") || h.Contains("订单")) return "订单";
        if (h.Contains("quantity") || h.Contains("数量")) return "库存";
        return "未知";
    }

    private async Task<List<object>> GetDataForHeaders(List<string> headers, string? source)
    {
        var h = string.Join(",", headers.Select(x => x.ToLower()));

        if (h.Contains("code") && (h.Contains("name") || h.Contains("名称")))
        {
            var products = await _db.Products.OrderBy(p => p.Code).ToListAsync();
            return products.Select(p => (object)new
            {
                Code = p.Code, Name = p.Name, Spec = p.Spec, Unit = p.Unit,
                Barcode = p.Barcode, PurchasePrice = p.PurchasePrice, SalePrice = p.SalePrice,
                MinStock = p.MinStock, MaxStock = p.MaxStock
            }).ToList();
        }

        if (h.Contains("customername") || h.Contains("客户名称") || h.Contains("客户"))
        {
            var customers = await _db.Customers.OrderBy(c => c.Code).ToListAsync();
            return customers.Select(c => (object)new
            {
                c.Code, c.Name, c.TaxNo, c.Contact, c.Phone,
                Type = c.Type == 0 ? "客户" : "供应商"
            }).ToList();
        }

        if (h.Contains("ordercode") || h.Contains("订单号"))
        {
            var orders = await _db.Orders
                .Include(o => o.Customer)
                .OrderByDescending(o => o.Id)
                .Take(100).ToListAsync();
            return orders.Select(o => (object)new
            {
                o.Code,
                CustomerName = o.Customer?.Name ?? "",
                o.TotalAmount,
                o.CreatedAt,
                Status = o.Status switch { 0 => "草稿", 1 => "待审批", 2 => "已审批", 3 => "已完成", _ => "未知" }
            }).ToList();
        }

        // Default: inventory data
        var inventory = await _db.Inventories
            .Include(i => i.Product)
            .Include(i => i.Warehouse)
            .OrderBy(i => i.Product!.Name)
            .ToListAsync();
        return inventory.Select(i => (object)new
        {
            ProductCode = i.Product?.Code ?? "",
            ProductName = i.Product?.Name ?? "",
            WarehouseName = i.Warehouse?.Name ?? "",
            i.Quantity
        }).ToList();
    }

    private static void ReplaceInParagraph(Paragraph para, Dictionary<string, string> replacements)
    {
        foreach (var run in para.Elements<Run>())
        {
            foreach (var text in run.Elements<Text>())
            {
                foreach (var kv in replacements)
                {
                    text.Text = text.Text.Replace("{{" + kv.Key.Trim('{', '}') + "}}", kv.Value);
                }
            }
        }
    }
}
