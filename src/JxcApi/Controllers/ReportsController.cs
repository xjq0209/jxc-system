using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using JxcApi.Data;
using JxcApi.Models;
using System.Drawing;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly AppDbContext _db;

    static ReportsController()
    {
#pragma warning disable CS0618
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
#pragma warning restore CS0618
    }

    public ReportsController(AppDbContext db) { _db = db; }

    // ──────────────────────────── Action endpoints ────────────────────────────

    /// <summary>
    /// GET api/reports/purchase-summary — Purchase summary grouped by supplier and product
    /// </summary>
    [HttpGet("purchase-summary")]
    public async Task<List<PurchaseSummaryItem>> PurchaseSummary(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int? supplierId)
    {
        return await GetPurchaseSummaryData(startDate, endDate, supplierId);
    }

    /// <summary>
    /// GET api/reports/sales-summary — Sales summary grouped by customer and product
    /// </summary>
    [HttpGet("sales-summary")]
    public async Task<List<SalesSummaryItem>> SalesSummary(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int? customerId)
    {
        return await GetSalesSummaryData(startDate, endDate, customerId);
    }

    /// <summary>
    /// GET api/reports/sales-profit — Aggregate sales profit analysis
    /// </summary>
    [HttpGet("sales-profit")]
    public async Task<SalesProfitReport> SalesProfit(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate)
    {
        return await GetSalesProfitData(startDate, endDate);
    }

    /// <summary>
    /// GET api/reports/inventory-monthly — Monthly inventory movement report
    /// </summary>
    [HttpGet("inventory-monthly")]
    public async Task<List<InventoryMonthlyItem>> InventoryMonthly(
        [FromQuery] int? warehouseId,
        [FromQuery] int year,
        [FromQuery] int month)
    {
        return await GetInventoryMonthlyData(warehouseId, year, month);
    }

    /// <summary>
    /// GET api/reports/receivables — Customer accounts receivable
    /// </summary>
    [HttpGet("receivables")]
    public async Task<List<ReceivableItem>> Receivables()
    {
        return await GetReceivablesData();
    }

    /// <summary>
    /// GET api/reports/payables — Supplier accounts payable
    /// </summary>
    [HttpGet("payables")]
    public async Task<List<PayableItem>> Payables()
    {
        return await GetPayablesData();
    }

    // ──────────────────────────── Excel Export ────────────────────────────

    /// <summary>
    /// GET api/reports/export/{reportType} — Export report to Excel (.xlsx)
    /// reportType: purchase | sales | profit | inventory | receivables | payables
    /// </summary>
    [HttpGet("export/{reportType}")]
    public async Task<IActionResult> Export(
        string reportType,
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int? supplierId,
        [FromQuery] int? customerId,
        [FromQuery] int? warehouseId,
        [FromQuery] int? year,
        [FromQuery] int? month)
    {
        using var package = new ExcelPackage();

        var ws = package.Workbook.Worksheets.Add("Report");

        switch (reportType.ToLower())
        {
            case "purchase":
                await ExportPurchaseAsync(ws, startDate, endDate, supplierId);
                break;
            case "sales":
                await ExportSalesAsync(ws, startDate, endDate, customerId);
                break;
            case "profit":
                await ExportProfitAsync(ws, startDate, endDate);
                break;
            case "inventory":
                if (!year.HasValue || !month.HasValue)
                    return BadRequest("year and month are required for inventory report");
                await ExportInventoryAsync(ws, warehouseId, year.Value, month.Value);
                break;
            case "receivables":
                await ExportReceivablesAsync(ws);
                break;
            case "payables":
                await ExportPayablesAsync(ws);
                break;
            default:
                return BadRequest($"Unknown report type: {reportType}. Valid types: purchase, sales, profit, inventory, receivables, payables");
        }

        var stream = new MemoryStream();
        await package.SaveAsAsync(stream);
        stream.Position = 0;
        return File(stream,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"{reportType}-report.xlsx");
    }

    // ──────────────────────────── Private query methods ────────────────────────────

    private async Task<List<PurchaseSummaryItem>> GetPurchaseSummaryData(
        DateTime? startDate, DateTime? endDate, int? supplierId)
    {
        var query = _db.Orders
            .Where(o => o.OrderType == 0 && o.Status >= 2);

        if (startDate.HasValue)
            query = query.Where(o => o.CreatedAt >= startDate.Value);
        if (endDate.HasValue)
            query = query.Where(o => o.CreatedAt <= endDate.Value);
        if (supplierId.HasValue)
            query = query.Where(o => o.CustomerId == supplierId.Value);

        var result = await query
            .Join(_db.OrderItems, o => o.Id, oi => oi.OrderId, (o, oi) => new { o, oi })
            .Join(_db.Products, x => x.oi.ProductId, p => p.Id, (x, p) => new { x.o, x.oi, p })
            .Join(_db.Customers, x => x.o.CustomerId, c => c.Id, (x, c) => new { x.o, x.oi, x.p, c })
            .GroupBy(x => new { SupplierName = x.c.Name, x.p.Id, x.p.Code, ProductName = x.p.Name })
            .Select(g => new PurchaseSummaryItem
            {
                SupplierName = g.Key.SupplierName,
                ProductCode = g.Key.Code,
                ProductName = g.Key.ProductName,
                TotalQuantity = g.Sum(x => x.oi.Quantity),
                TotalAmount = g.Sum(x => x.oi.Amount),
                OrderCount = g.Select(x => x.o.Id).Distinct().Count()
            })
            .OrderBy(x => x.SupplierName)
            .ThenBy(x => x.ProductName)
            .ToListAsync();

        return result;
    }

    private async Task<List<SalesSummaryItem>> GetSalesSummaryData(
        DateTime? startDate, DateTime? endDate, int? customerId)
    {
        var query = _db.Orders
            .Where(o => o.OrderType == 1 && o.Status >= 2);

        if (startDate.HasValue)
            query = query.Where(o => o.CreatedAt >= startDate.Value);
        if (endDate.HasValue)
            query = query.Where(o => o.CreatedAt <= endDate.Value);
        if (customerId.HasValue)
            query = query.Where(o => o.CustomerId == customerId.Value);

        var result = await query
            .Join(_db.OrderItems, o => o.Id, oi => oi.OrderId, (o, oi) => new { o, oi })
            .Join(_db.Products, x => x.oi.ProductId, p => p.Id, (x, p) => new { x.o, x.oi, p })
            .Join(_db.Customers, x => x.o.CustomerId, c => c.Id, (x, c) => new { x.o, x.oi, x.p, c })
            .GroupBy(x => new { x.c.Name, x.p.Id, x.p.Code, x.p.PurchasePrice, ProductName = x.p.Name })
            .Select(g => new SalesSummaryItem
            {
                CustomerName = g.Key.Name,
                ProductCode = g.Key.Code,
                ProductName = g.Key.ProductName,
                TotalQuantity = g.Sum(x => x.oi.Quantity),
                TotalAmount = g.Sum(x => x.oi.Amount),
                TotalCost = g.Sum(x => x.oi.Quantity) * g.Key.PurchasePrice,
                Profit = g.Sum(x => x.oi.Amount) - (g.Sum(x => x.oi.Quantity) * g.Key.PurchasePrice),
                OrderCount = g.Select(x => x.o.Id).Distinct().Count()
            })
            .OrderBy(x => x.CustomerName)
            .ThenBy(x => x.ProductName)
            .ToListAsync();

        return result;
    }

    private async Task<SalesProfitReport> GetSalesProfitData(
        DateTime? startDate, DateTime? endDate)
    {
        var query = _db.Orders
            .Where(o => o.OrderType == 1 && o.Status >= 2);

        if (startDate.HasValue)
            query = query.Where(o => o.CreatedAt >= startDate.Value);
        if (endDate.HasValue)
            query = query.Where(o => o.CreatedAt <= endDate.Value);

        var data = await query
            .Join(_db.OrderItems, o => o.Id, oi => oi.OrderId, (o, oi) => new { o, oi })
            .Join(_db.Products, x => x.oi.ProductId, p => p.Id, (x, p) => new { x.o, x.oi, p })
            .GroupBy(x => 1) // single group for aggregation
            .Select(g => new SalesProfitReport
            {
                TotalRevenue = g.Sum(x => x.oi.Amount),
                TotalCost = g.Sum(x => x.oi.Quantity * x.p.PurchasePrice),
                OrderCount = g.Select(x => x.o.Id).Distinct().Count()
            })
            .FirstOrDefaultAsync();

        if (data == null)
        {
            return new SalesProfitReport { TotalRevenue = 0, TotalCost = 0, GrossProfit = 0, GrossMargin = 0, OrderCount = 0 };
        }

        data.GrossProfit = data.TotalRevenue - data.TotalCost;
        data.GrossMargin = data.TotalRevenue > 0
            ? Math.Round(data.GrossProfit / data.TotalRevenue * 100, 2)
            : 0;

        return data;
    }

    private async Task<List<InventoryMonthlyItem>> GetInventoryMonthlyData(
        int? warehouseId, int year, int month)
    {
        var monthStart = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var monthEnd = monthStart.AddMonths(1);

        // Get all inventory entries for the specified warehouse
        var inventoryQuery = _db.Inventories.Include(i => i.Product).AsQueryable();
        if (warehouseId.HasValue)
            inventoryQuery = inventoryQuery.Where(i => i.WarehouseId == warehouseId.Value);

        var inventories = await inventoryQuery.ToListAsync();

        // Get all logs within the month for these product/warehouse combinations
        var productIds = inventories.Select(i => i.ProductId).Distinct().ToList();
        var warehouseIds = inventories.Select(i => i.WarehouseId).Distinct().ToList();

        var logs = await _db.InventoryLogs
            .Where(l => productIds.Contains(l.ProductId)
                     && warehouseIds.Contains(l.WarehouseId)
                     && l.CreatedAt >= monthStart
                     && l.CreatedAt < monthEnd)
            .ToListAsync();

        var logGroups = logs
            .GroupBy(l => new { l.ProductId, l.WarehouseId })
            .ToDictionary(
                g => g.Key,
                g => new
                {
                    InQuantity = g.Where(l => l.ChangeType == 0).Sum(l => l.QuantityChange),
                    OutQuantity = g.Where(l => l.ChangeType == 1).Sum(l => l.QuantityChange)
                });

        var result = inventories.Select(inv =>
        {
            var key = new { inv.ProductId, inv.WarehouseId };
            var inQty = logGroups.TryGetValue(key, out var lg) ? lg.InQuantity : 0;
            var outQty = logGroups.TryGetValue(key, out var lg2) ? lg2.OutQuantity : 0;

            // BeginQuantity = current Quantity - InQuantity + OutQuantity (reverse-engineer from current)
            var beginQty = inv.Quantity - inQty + outQty;
            var endQty = inv.Quantity;

            return new InventoryMonthlyItem
            {
                ProductCode = inv.Product?.Code ?? "",
                ProductName = inv.Product?.Name ?? "",
                Spec = inv.Product?.Spec ?? "",
                Unit = inv.Product?.Unit ?? "",
                BeginQuantity = beginQty,
                InQuantity = inQty,
                OutQuantity = outQty,
                EndQuantity = endQty
            };
        })
        .Where(x => x.BeginQuantity != 0 || x.InQuantity != 0 || x.OutQuantity != 0 || x.EndQuantity != 0)
        .OrderBy(x => x.ProductCode)
        .ToList();

        return result;
    }

    private async Task<List<ReceivableItem>> GetReceivablesData()
    {
        var result = await _db.Orders
            .Where(o => o.OrderType == 1 && o.Status >= 2)
            .Join(_db.Customers, o => o.CustomerId, c => c.Id, (o, c) => new { o, c })
            .Where(x => x.c.Type == 0) // customers only
            .GroupBy(x => new { x.c.Id, x.c.Name })
            .Select(g => new ReceivableItem
            {
                CustomerId = g.Key.Id,
                CustomerName = g.Key.Name,
                TotalSales = g.Sum(x => x.o.TotalAmount),
                TotalReceived = 0,
                Balance = g.Sum(x => x.o.TotalAmount)
            })
            .OrderByDescending(x => x.Balance)
            .ToListAsync();

        return result;
    }

    private async Task<List<PayableItem>> GetPayablesData()
    {
        var result = await _db.Orders
            .Where(o => o.OrderType == 0 && o.Status >= 2)
            .Join(_db.Customers, o => o.CustomerId, c => c.Id, (o, c) => new { o, c })
            .Where(x => x.c.Type == 1) // suppliers only
            .GroupBy(x => new { x.c.Id, x.c.Name })
            .Select(g => new PayableItem
            {
                SupplierId = g.Key.Id,
                SupplierName = g.Key.Name,
                TotalPurchases = g.Sum(x => x.o.TotalAmount),
                TotalPaid = 0,
                Balance = g.Sum(x => x.o.TotalAmount)
            })
            .OrderByDescending(x => x.Balance)
            .ToListAsync();

        return result;
    }

    // ──────────────────────────── Private export helpers ────────────────────────────

    private async Task ExportPurchaseAsync(ExcelWorksheet ws, DateTime? startDate, DateTime? endDate, int? supplierId)
    {
        var data = await GetPurchaseSummaryData(startDate, endDate, supplierId);
        var headers = new[] { "供应商", "商品编码", "商品名称", "采购数量", "采购金额", "订单数" };
        WriteHeaders(ws, headers);

        for (int i = 0; i < data.Count; i++)
        {
            var row = i + 2;
            ws.Cells[row, 1].Value = data[i].SupplierName;
            ws.Cells[row, 2].Value = data[i].ProductCode;
            ws.Cells[row, 3].Value = data[i].ProductName;
            ws.Cells[row, 4].Value = data[i].TotalQuantity;
            ws.Cells[row, 5].Value = data[i].TotalAmount;
            ws.Cells[row, 6].Value = data[i].OrderCount;
        }
        ws.Cells.AutoFitColumns();
    }

    private async Task ExportSalesAsync(ExcelWorksheet ws, DateTime? startDate, DateTime? endDate, int? customerId)
    {
        var data = await GetSalesSummaryData(startDate, endDate, customerId);
        var headers = new[] { "客户名称", "商品编码", "商品名称", "销售数量", "销售金额", "成本", "利润", "订单数" };
        WriteHeaders(ws, headers);

        for (int i = 0; i < data.Count; i++)
        {
            var row = i + 2;
            ws.Cells[row, 1].Value = data[i].CustomerName;
            ws.Cells[row, 2].Value = data[i].ProductCode;
            ws.Cells[row, 3].Value = data[i].ProductName;
            ws.Cells[row, 4].Value = data[i].TotalQuantity;
            ws.Cells[row, 5].Value = data[i].TotalAmount;
            ws.Cells[row, 6].Value = data[i].TotalCost;
            ws.Cells[row, 7].Value = data[i].Profit;
            ws.Cells[row, 8].Value = data[i].OrderCount;
        }
        ws.Cells.AutoFitColumns();
    }

    private async Task ExportProfitAsync(ExcelWorksheet ws, DateTime? startDate, DateTime? endDate)
    {
        var data = await GetSalesProfitData(startDate, endDate);
        var headers = new[] { "总收入", "总成本", "毛利", "毛利率(%)", "订单数" };
        WriteHeaders(ws, headers);

        ws.Cells[2, 1].Value = data.TotalRevenue;
        ws.Cells[2, 2].Value = data.TotalCost;
        ws.Cells[2, 3].Value = data.GrossProfit;
        ws.Cells[2, 4].Value = data.GrossMargin;
        ws.Cells[2, 5].Value = data.OrderCount;

        // Format currency columns
        ws.Cells[2, 1].Style.Numberformat.Format = "#,##0.00";
        ws.Cells[2, 2].Style.Numberformat.Format = "#,##0.00";
        ws.Cells[2, 3].Style.Numberformat.Format = "#,##0.00";

        ws.Cells.AutoFitColumns();
    }

    private async Task ExportInventoryAsync(ExcelWorksheet ws, int? warehouseId, int year, int month)
    {
        var data = await GetInventoryMonthlyData(warehouseId, year, month);
        var headers = new[] { "商品编码", "商品名称", "规格", "单位", "期初数量", "入库数量", "出库数量", "期末数量" };
        WriteHeaders(ws, headers);

        for (int i = 0; i < data.Count; i++)
        {
            var row = i + 2;
            ws.Cells[row, 1].Value = data[i].ProductCode;
            ws.Cells[row, 2].Value = data[i].ProductName;
            ws.Cells[row, 3].Value = data[i].Spec;
            ws.Cells[row, 4].Value = data[i].Unit;
            ws.Cells[row, 5].Value = data[i].BeginQuantity;
            ws.Cells[row, 6].Value = data[i].InQuantity;
            ws.Cells[row, 7].Value = data[i].OutQuantity;
            ws.Cells[row, 8].Value = data[i].EndQuantity;
        }
        ws.Cells.AutoFitColumns();
    }

    private async Task ExportReceivablesAsync(ExcelWorksheet ws)
    {
        var data = await GetReceivablesData();
        var headers = new[] { "客户ID", "客户名称", "销售总额", "已收款", "应收余额" };
        WriteHeaders(ws, headers);

        for (int i = 0; i < data.Count; i++)
        {
            var row = i + 2;
            ws.Cells[row, 1].Value = data[i].CustomerId;
            ws.Cells[row, 2].Value = data[i].CustomerName;
            ws.Cells[row, 3].Value = data[i].TotalSales;
            ws.Cells[row, 4].Value = data[i].TotalReceived;
            ws.Cells[row, 5].Value = data[i].Balance;
        }
        ws.Cells.AutoFitColumns();
    }

    private async Task ExportPayablesAsync(ExcelWorksheet ws)
    {
        var data = await GetPayablesData();
        var headers = new[] { "供应商ID", "供应商名称", "采购总额", "已付款", "应付余额" };
        WriteHeaders(ws, headers);

        for (int i = 0; i < data.Count; i++)
        {
            var row = i + 2;
            ws.Cells[row, 1].Value = data[i].SupplierId;
            ws.Cells[row, 2].Value = data[i].SupplierName;
            ws.Cells[row, 3].Value = data[i].TotalPurchases;
            ws.Cells[row, 4].Value = data[i].TotalPaid;
            ws.Cells[row, 5].Value = data[i].Balance;
        }
        ws.Cells.AutoFitColumns();
    }

    /// <summary>
    /// Writes formatted header row to the worksheet
    /// </summary>
    private static void WriteHeaders(ExcelWorksheet ws, string[] headers)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cells[1, i + 1];
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Font.Size = 11;
            cell.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
            cell.Style.Fill.BackgroundColor.SetColor(Color.LightGray);
            cell.Style.Border.BorderAround(OfficeOpenXml.Style.ExcelBorderStyle.Thin);
        }
    }
}

// DTOs for report endpoints

public record PurchaseSummaryItem
{
    public string SupplierName { get; init; } = string.Empty;
    public string ProductCode { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public decimal TotalQuantity { get; init; }
    public decimal TotalAmount { get; init; }
    public int OrderCount { get; init; }
}

public record SalesSummaryItem
{
    public string CustomerName { get; init; } = string.Empty;
    public string ProductCode { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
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
    public string ProductCode { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public string Spec { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public decimal BeginQuantity { get; init; }
    public decimal InQuantity { get; init; }
    public decimal OutQuantity { get; init; }
    public decimal EndQuantity { get; init; }
}

public record ReceivableItem
{
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public decimal TotalSales { get; init; }
    public decimal TotalReceived { get; init; }
    public decimal Balance { get; init; }
}

public record PayableItem
{
    public int SupplierId { get; init; }
    public string SupplierName { get; init; } = string.Empty;
    public decimal TotalPurchases { get; init; }
    public decimal TotalPaid { get; init; }
    public decimal Balance { get; init; }
}
