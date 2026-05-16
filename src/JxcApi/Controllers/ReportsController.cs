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

    /// <summary>
    /// GET api/reports/purchase-summary — Purchase summary grouped by supplier and product
    /// </summary>
    [HttpGet("purchase-summary")]
    public async Task<List<PurchaseSummaryItem>> PurchaseSummary(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int? supplierId)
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

    /// <summary>
    /// GET api/reports/sales-summary — Sales summary grouped by customer and product
    /// </summary>
    [HttpGet("sales-summary")]
    public async Task<List<SalesSummaryItem>> SalesSummary(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int? customerId)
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

    /// <summary>
    /// GET api/reports/sales-profit — Aggregate sales profit analysis
    /// </summary>
    [HttpGet("sales-profit")]
    public async Task<SalesProfitReport> SalesProfit(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate)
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

    /// <summary>
    /// GET api/reports/inventory-monthly — Monthly inventory movement report
    /// </summary>
    [HttpGet("inventory-monthly")]
    public async Task<List<InventoryMonthlyItem>> InventoryMonthly(
        [FromQuery] int? warehouseId,
        [FromQuery] int year,
        [FromQuery] int month)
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

    /// <summary>
    /// GET api/reports/receivables — Customer accounts receivable
    /// </summary>
    [HttpGet("receivables")]
    public async Task<List<ReceivableItem>> Receivables()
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

    /// <summary>
    /// GET api/reports/payables — Supplier accounts payable
    /// </summary>
    [HttpGet("payables")]
    public async Task<List<PayableItem>> Payables()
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
