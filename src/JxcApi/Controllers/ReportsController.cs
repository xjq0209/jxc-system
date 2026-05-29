using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;
using JxcApi.Models;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly AppDbContext _db;
    public ReportsController(AppDbContext db) { _db = db; }

    // ── 查询端点 ──
    [HttpGet("purchase-summary")]
    public async Task<List<PurchaseSummaryItem>> PurchaseSummary(
        [FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate, [FromQuery] int? supplierId)
        => await GetPurchaseSummaryData(startDate, endDate, supplierId);

    [HttpGet("sales-summary")]
    public async Task<List<SalesSummaryItem>> SalesSummary(
        [FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate, [FromQuery] int? customerId)
        => await GetSalesSummaryData(startDate, endDate, customerId);

    [HttpGet("sales-profit")]
    public async Task<SalesProfitReport> SalesProfit(
        [FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate)
        => await GetSalesProfitData(startDate, endDate);

    [HttpGet("inventory-monthly")]
    public async Task<IActionResult> InventoryMonthly(
        [FromQuery] int? warehouseId, [FromQuery] int? year, [FromQuery] int? month)
    {
        var y = year ?? DateTime.Now.Year;
        var m = month ?? DateTime.Now.Month;
        return Ok(await GetInventoryMonthlyData(warehouseId, y, m));
    }

    [HttpGet("receivables")]
    public async Task<List<ReceivableItem>> Receivables() => await GetReceivablesData();

    [HttpGet("payables")]
    public async Task<List<PayableItem>> Payables() => await GetPayablesData();

    // ── Excel 导出 ──
    [HttpGet("export/{reportType}")]
    public async Task<IActionResult> Export(string reportType,
        [FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate,
        [FromQuery] int? supplierId, [FromQuery] int? customerId, [FromQuery] int? warehouseId,
        [FromQuery] int? year, [FromQuery] int? month)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Report");

        switch (reportType.ToLower())
        {
            case "purchase": await ExportPurchaseAsync(ws, startDate, endDate, supplierId); break;
            case "sales": await ExportSalesAsync(ws, startDate, endDate, customerId); break;
            case "profit": await ExportProfitAsync(ws, startDate, endDate); break;
            case "inventory":
                var y = year ?? DateTime.Now.Year;
                var m = month ?? DateTime.Now.Month;
                await ExportInventoryAsync(ws, warehouseId, y, m); break;
            case "receivables": await ExportReceivablesAsync(ws); break;
            case "payables": await ExportPayablesAsync(ws); break;
            default: return BadRequest("未知报表类型");
        }

        ws.Columns().AdjustToContents();

        var stream = new MemoryStream();
        wb.SaveAs(stream);
        stream.Position = 0;
        return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"{reportType}-report.xlsx");
    }

    // ── 查询方法 ──
    private async Task<List<PurchaseSummaryItem>> GetPurchaseSummaryData(
        DateTime? startDate, DateTime? endDate, int? supplierId)
    {
        var q = _db.Orders.Where(o => o.OrderType == 0 && o.Status == 3);
        if (startDate.HasValue) q = q.Where(o => o.CreatedAt >= startDate.Value);
        if (endDate.HasValue) q = q.Where(o => o.CreatedAt < endDate.Value.AddDays(1));
        if (supplierId.HasValue) q = q.Where(o => o.CustomerId == supplierId.Value);

        var raw = await q.Join(_db.OrderItems, o => o.Id, oi => oi.OrderId, (o, oi) => new { o, oi })
            .Join(_db.Products, x => x.oi.ProductId, p => p.Id, (x, p) => new { x.o, x.oi, p })
            .Join(_db.Customers, x => x.o.CustomerId, c => c.Id, (x, c) => new { x.o, x.oi, x.p, c })
            .ToListAsync();

        return raw
            .GroupBy(x => new { SupplierName = x.c.Name, x.p.Code, ProductName = x.p.Name })
            .Select(g => new PurchaseSummaryItem
            {
                SupplierName = g.Key.SupplierName,
                ProductCode = g.Key.Code,
                ProductName = g.Key.ProductName,
                TotalQuantity = g.Sum(x => x.oi.Quantity),
                TotalAmount = g.Sum(x => x.oi.Amount),
                OrderCount = g.Select(x => x.o.Id).Distinct().Count()
            })
            .OrderBy(x => x.SupplierName).ThenBy(x => x.ProductName)
            .ToList();
    }

    private async Task<List<SalesSummaryItem>> GetSalesSummaryData(
        DateTime? startDate, DateTime? endDate, int? customerId)
    {
        var q = _db.Orders.Where(o => o.OrderType == 1 && o.Status == 3);
        if (startDate.HasValue) q = q.Where(o => o.CreatedAt >= startDate.Value);
        if (endDate.HasValue) q = q.Where(o => o.CreatedAt < endDate.Value.AddDays(1));
        if (customerId.HasValue) q = q.Where(o => o.CustomerId == customerId.Value);

        var raw = await q.Join(_db.OrderItems, o => o.Id, oi => oi.OrderId, (o, oi) => new { o, oi })
            .Join(_db.Products, x => x.oi.ProductId, p => p.Id, (x, p) => new { x.o, x.oi, p })
            .Join(_db.Customers, x => x.o.CustomerId, c => c.Id, (x, c) => new { x.o, x.oi, x.p, c })
            .ToListAsync();

        return raw
            .GroupBy(x => new { CustomerName = x.c.Name, x.p.Code, x.p.PurchasePrice, ProductName = x.p.Name })
            .Select(g => new SalesSummaryItem
            {
                CustomerName = g.Key.CustomerName,
                ProductCode = g.Key.Code,
                ProductName = g.Key.ProductName,
                TotalQuantity = g.Sum(x => x.oi.Quantity),
                TotalAmount = g.Sum(x => x.oi.Amount),
                TotalCost = g.Sum(x => x.oi.Quantity) * g.Key.PurchasePrice,
                Profit = g.Sum(x => x.oi.Amount) - g.Sum(x => x.oi.Quantity) * g.Key.PurchasePrice,
                OrderCount = g.Select(x => x.o.Id).Distinct().Count()
            })
            .OrderBy(x => x.CustomerName).ThenBy(x => x.ProductName)
            .ToList();
    }

    private async Task<SalesProfitReport> GetSalesProfitData(DateTime? startDate, DateTime? endDate)
    {
        var q = _db.Orders.Where(o => o.OrderType == 1 && o.Status == 3);
        if (startDate.HasValue) q = q.Where(o => o.CreatedAt >= startDate.Value);
        if (endDate.HasValue) q = q.Where(o => o.CreatedAt < endDate.Value.AddDays(1));

        var raw = await q.Join(_db.OrderItems, o => o.Id, oi => oi.OrderId, (o, oi) => new { o, oi })
            .Join(_db.Products, x => x.oi.ProductId, p => p.Id, (x, p) => new { x.o, x.oi, p })
            .ToListAsync();

        var data = raw
            .GroupBy(x => 1).Select(g => new SalesProfitReport {
                TotalRevenue = g.Sum(x => x.oi.Amount),
                TotalCost = g.Sum(x => x.oi.Quantity * x.p.PurchasePrice),
                OrderCount = g.Select(x => x.o.Id).Distinct().Count()
            }).FirstOrDefault();

        if (data == null) return new SalesProfitReport();
        data.GrossProfit = data.TotalRevenue - data.TotalCost;
        data.GrossMargin = data.TotalRevenue > 0 ? Math.Round(data.GrossProfit / data.TotalRevenue * 100, 2) : 0;
        return data;
    }

    private async Task<List<InventoryMonthlyItem>> GetInventoryMonthlyData(int? warehouseId, int year, int month)
    {
        var monthStart = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var monthEnd = monthStart.AddMonths(1);
        var invQuery = _db.Inventories.Include(i => i.Product).AsQueryable();
        if (warehouseId.HasValue) invQuery = invQuery.Where(i => i.WarehouseId == warehouseId.Value);
        var inventories = await invQuery.ToListAsync();
        var pIds = inventories.Select(i => i.ProductId).Distinct().ToList();
        var wIds = inventories.Select(i => i.WarehouseId).Distinct().ToList();

        var allLogs = await _db.InventoryLogs
            .Where(l => pIds.Contains(l.ProductId) && wIds.Contains(l.WarehouseId))
            .ToListAsync();

        var monthLogs = allLogs.Where(l => l.CreatedAt >= monthStart && l.CreatedAt < monthEnd).ToList();
        var futureLogs = allLogs.Where(l => l.CreatedAt >= monthEnd).ToList();

        var monthGroups = monthLogs.GroupBy(l => new { l.ProductId, l.WarehouseId })
            .ToDictionary(g => g.Key, g => new {
                In = g.Where(l => l.ChangeType == 0).Sum(l => l.QuantityChange),
                Out = g.Where(l => l.ChangeType == 1).Sum(l => l.QuantityChange)
            });

        var futureGroups = futureLogs.GroupBy(l => new { l.ProductId, l.WarehouseId })
            .ToDictionary(g => g.Key, g => new {
                In = g.Where(l => l.ChangeType == 0).Sum(l => l.QuantityChange),
                Out = g.Where(l => l.ChangeType == 1).Sum(l => l.QuantityChange)
            });

        return inventories.Select(inv => {
            var key = new { inv.ProductId, inv.WarehouseId };
            var lg = monthGroups.TryGetValue(key, out var v) ? v : null;
            var fg = futureGroups.TryGetValue(key, out var fv) ? fv : null;
            var endQty = inv.Quantity - (fg?.In ?? 0) + (fg?.Out ?? 0);
            var beginQty = endQty - (lg?.In ?? 0) + (lg?.Out ?? 0);
            return new InventoryMonthlyItem {
                ProductCode = inv.Product?.Code ?? "", ProductName = inv.Product?.Name ?? "",
                Spec = inv.Product?.Spec ?? "", Unit = inv.Product?.Unit ?? "",
                BeginQuantity = beginQty, InQuantity = lg?.In ?? 0,
                OutQuantity = lg?.Out ?? 0, EndQuantity = endQty
            };
        }).Where(x => x.BeginQuantity != 0 || x.InQuantity != 0 || x.OutQuantity != 0 || x.EndQuantity != 0)
            .OrderBy(x => x.ProductCode).ToList();
    }

    private async Task<List<ReceivableItem>> GetReceivablesData()
    {
        var raw = await _db.Orders
            .Where(o => o.OrderType == 1 && o.Status == 3)
            .Join(_db.Customers, o => o.CustomerId, c => c.Id, (o, c) => new { o, c })
            .Where(x => x.c.Type == 0)
            .ToListAsync();

        return raw
            .GroupBy(x => new { x.c.Id, x.c.Name })
            .Select(g => new ReceivableItem
            {
                CustomerId = g.Key.Id,
                CustomerName = g.Key.Name,
                TotalSales = g.Sum(x => x.o.TotalAmount),
                Balance = g.Sum(x => x.o.TotalAmount)
            })
            .OrderByDescending(x => x.Balance).ToList();
    }

    private async Task<List<PayableItem>> GetPayablesData()
    {
        var raw = await _db.Orders
            .Where(o => o.OrderType == 0 && o.Status == 3)
            .Join(_db.Customers, o => o.CustomerId, c => c.Id, (o, c) => new { o, c })
            .Where(x => x.c.Type == 1)
            .ToListAsync();

        return raw
            .GroupBy(x => new { x.c.Id, x.c.Name })
            .Select(g => new PayableItem
            {
                SupplierId = g.Key.Id,
                SupplierName = g.Key.Name,
                TotalPurchases = g.Sum(x => x.o.TotalAmount),
                Balance = g.Sum(x => x.o.TotalAmount)
            })
            .OrderByDescending(x => x.Balance).ToList();
    }

    // ── 导出方法 ──
    private static void WriteHeaders(IXLWorksheet ws, string[] headers)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            var c = ws.Cell(1, i + 1);
            c.Value = headers[i];
            c.Style.Font.SetBold();
            c.Style.Fill.SetBackgroundColor(XLColor.LightGray);
            c.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
        }
    }

    private async Task ExportPurchaseAsync(IXLWorksheet ws, DateTime? sd, DateTime? ed, int? sid)
    {
        var data = await GetPurchaseSummaryData(sd, ed, sid);
        WriteHeaders(ws, new[] { "供应商", "商品编码", "商品名称", "采购数量", "采购金额", "订单数" });
        for (int i = 0; i < data.Count; i++)
        {
            var r = i + 2;
            ws.Cell(r, 1).Value = data[i].SupplierName;
            ws.Cell(r, 2).Value = data[i].ProductCode;
            ws.Cell(r, 3).Value = data[i].ProductName;
            ws.Cell(r, 4).Value = data[i].TotalQuantity;
            ws.Cell(r, 5).Value = data[i].TotalAmount;
            ws.Cell(r, 6).Value = data[i].OrderCount;
        }
    }

    private async Task ExportSalesAsync(IXLWorksheet ws, DateTime? sd, DateTime? ed, int? cid)
    {
        var data = await GetSalesSummaryData(sd, ed, cid);
        WriteHeaders(ws, new[] { "客户名称", "商品编码", "商品名称", "销售数量", "销售金额", "成本", "利润", "订单数" });
        for (int i = 0; i < data.Count; i++)
        {
            var r = i + 2;
            ws.Cell(r, 1).Value = data[i].CustomerName;
            ws.Cell(r, 2).Value = data[i].ProductCode;
            ws.Cell(r, 3).Value = data[i].ProductName;
            ws.Cell(r, 4).Value = data[i].TotalQuantity;
            ws.Cell(r, 5).Value = data[i].TotalAmount;
            ws.Cell(r, 6).Value = data[i].TotalCost;
            ws.Cell(r, 7).Value = data[i].Profit;
            ws.Cell(r, 8).Value = data[i].OrderCount;
        }
    }

    private async Task ExportProfitAsync(IXLWorksheet ws, DateTime? sd, DateTime? ed)
    {
        var d = await GetSalesProfitData(sd, ed);
        WriteHeaders(ws, new[] { "总收入", "总成本", "毛利", "毛利率(%)", "订单数" });
        ws.Cell(2, 1).Value = d.TotalRevenue;
        ws.Cell(2, 2).Value = d.TotalCost;
        ws.Cell(2, 3).Value = d.GrossProfit;
        ws.Cell(2, 4).Value = d.GrossMargin;
        ws.Cell(2, 5).Value = d.OrderCount;
        ws.Cell(2, 1).Style.NumberFormat.SetFormat("#,##0.00");
        ws.Cell(2, 2).Style.NumberFormat.SetFormat("#,##0.00");
        ws.Cell(2, 3).Style.NumberFormat.SetFormat("#,##0.00");
    }

    private async Task ExportInventoryAsync(IXLWorksheet ws, int? wid, int y, int m)
    {
        var data = await GetInventoryMonthlyData(wid, y, m);
        WriteHeaders(ws, new[] { "商品编码", "商品名称", "规格", "单位", "期初数量", "入库数量", "出库数量", "期末数量" });
        for (int i = 0; i < data.Count; i++)
        {
            var r = i + 2;
            ws.Cell(r, 1).Value = data[i].ProductCode;
            ws.Cell(r, 2).Value = data[i].ProductName;
            ws.Cell(r, 3).Value = data[i].Spec;
            ws.Cell(r, 4).Value = data[i].Unit;
            ws.Cell(r, 5).Value = data[i].BeginQuantity;
            ws.Cell(r, 6).Value = data[i].InQuantity;
            ws.Cell(r, 7).Value = data[i].OutQuantity;
            ws.Cell(r, 8).Value = data[i].EndQuantity;
        }
    }

    private async Task ExportReceivablesAsync(IXLWorksheet ws)
    {
        var data = await GetReceivablesData();
        WriteHeaders(ws, new[] { "客户名称", "销售总额", "应收余额" });
        for (int i = 0; i < data.Count; i++)
        {
            var r = i + 2;
            ws.Cell(r, 1).Value = data[i].CustomerName;
            ws.Cell(r, 2).Value = data[i].TotalSales;
            ws.Cell(r, 3).Value = data[i].Balance;
        }
    }

    private async Task ExportPayablesAsync(IXLWorksheet ws)
    {
        var data = await GetPayablesData();
        WriteHeaders(ws, new[] { "供应商名称", "采购总额", "应付余额" });
        for (int i = 0; i < data.Count; i++)
        {
            var r = i + 2;
            ws.Cell(r, 1).Value = data[i].SupplierName;
            ws.Cell(r, 2).Value = data[i].TotalPurchases;
            ws.Cell(r, 3).Value = data[i].Balance;
        }
    }
}

// DTOs
public record PurchaseSummaryItem
{
    public string SupplierName { get; init; } = "";
    public string ProductCode { get; init; } = "";
    public string ProductName { get; init; } = "";
    public decimal TotalQuantity { get; init; }
    public decimal TotalAmount { get; init; }
    public int OrderCount { get; init; }
}

public record SalesSummaryItem
{
    public string CustomerName { get; init; } = "";
    public string ProductCode { get; init; } = "";
    public string ProductName { get; init; } = "";
    public decimal TotalQuantity { get; init; }
    public decimal TotalAmount { get; init; }
    public decimal TotalCost { get; init; }
    public decimal Profit { get; init; }
    public int OrderCount { get; init; }
}

public class SalesProfitReport
{
    public decimal TotalRevenue { get; set; }
    public decimal TotalCost { get; set; }
    public decimal GrossProfit { get; set; }
    public decimal GrossMargin { get; set; }
    public int OrderCount { get; set; }
}

public record InventoryMonthlyItem
{
    public string ProductCode { get; init; } = "";
    public string ProductName { get; init; } = "";
    public string Spec { get; init; } = "";
    public string Unit { get; init; } = "";
    public decimal BeginQuantity { get; init; }
    public decimal InQuantity { get; init; }
    public decimal OutQuantity { get; init; }
    public decimal EndQuantity { get; init; }
}

public record ReceivableItem
{
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = "";
    public decimal TotalSales { get; init; }
    public decimal Balance { get; init; }
}

public record PayableItem
{
    public int SupplierId { get; init; }
    public string SupplierName { get; init; } = "";
    public decimal TotalPurchases { get; init; }
    public decimal Balance { get; init; }
}
