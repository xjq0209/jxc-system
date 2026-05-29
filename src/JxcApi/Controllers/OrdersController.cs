using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;
using JxcApi.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.IO;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _db;
    public OrdersController(AppDbContext db) { _db = db; QuestPDF.Settings.License = LicenseType.Community; }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? orderType, [FromQuery] int? status,
        [FromQuery] int? year, [FromQuery] int? month,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        var query = _db.Orders
            .Include(o => o.Customer)
            .Include(o => o.Warehouse)
            .Include(o => o.Items)!
                .ThenInclude(i => i.Product)
            .AsNoTracking();

        if (orderType.HasValue)
            query = query.Where(o => o.OrderType == orderType.Value);
        if (status.HasValue)
            query = query.Where(o => o.Status == status.Value);
        if (year.HasValue)
            query = query.Where(o => o.CreatedAt.Year == year.Value);
        if (month.HasValue)
            query = query.Where(o => o.CreatedAt.Month == month.Value);

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(o => o.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { total, page, pageSize, items });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var o = await _db.Orders
            .Include(o => o.Customer)
            .Include(o => o.Warehouse)
            .Include(o => o.Items)!
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id);
        return o == null ? NotFound() : Ok(o);
    }

    [HttpPost]
    public async Task<IActionResult> Create(OrderRequest req)
    {
        if (req.Items == null || req.Items.Count == 0)
            return BadRequest(new { message = "订单至少需要一个商品" });
        if (req.Items.Any(i => i.Quantity <= 0))
            return BadRequest(new { message = "商品数量必须大于0" });
        if (!await _db.Customers.AnyAsync(c => c.Id == req.CustomerId))
            return BadRequest(new { message = "客户/供应商不存在" });
        if (!await _db.Warehouses.AnyAsync(w => w.Id == req.WarehouseId))
            return BadRequest(new { message = "仓库不存在" });

        var userId = GetUserId();
        var order = new Order
        {
            OrderType = req.OrderType,
            CustomerId = req.CustomerId,
            ContractId = req.ContractId,
            WarehouseId = req.WarehouseId,
            Status = 0,
            CreatedBy = userId,
            CreatedAt = DateTime.UtcNow,
            Items = req.Items.Select(i => new OrderItem
            {
                ProductId = i.ProductId,
                Quantity = i.Quantity,
                Price = i.Price,
                Amount = i.Quantity * i.Price
            }).ToList()
        };
        order.TotalAmount = order.Items.Sum(i => i.Amount);
        order.Code = await GenerateCode(_db, req.OrderType);

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, OrderRequest req)
    {
        if (req.Items == null || req.Items.Count == 0)
            return BadRequest(new { message = "订单至少需要一个商品" });
        if (req.Items.Any(i => i.Quantity <= 0))
            return BadRequest(new { message = "商品数量必须大于0" });

        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null) return NotFound();
        if (order.Status != 0) return BadRequest("只有草稿订单可编辑");

        order.CustomerId = req.CustomerId;
        order.ContractId = req.ContractId;
        order.WarehouseId = req.WarehouseId;

        _db.OrderItems.RemoveRange(order.Items);
        order.Items = req.Items.Select(i => new OrderItem
        {
            OrderId = order.Id,
            ProductId = i.ProductId,
            Quantity = i.Quantity,
            Price = i.Price,
            Amount = i.Quantity * i.Price
        }).ToList();
        order.TotalAmount = order.Items.Sum(i => i.Amount);

        await _db.SaveChangesAsync();
        return Ok(order);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return NotFound();
        if (order.Status != 0) return BadRequest("只有草稿订单可删除");

        _db.Orders.Remove(order);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("{id}/submit")]
    public async Task<IActionResult> Submit(int id)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return NotFound();
        if (order.Status != 0) return BadRequest("只有草稿订单可提交审批");

        order.Status = 1;
        await _db.SaveChangesAsync();
        return Ok(order);
    }

    [HttpPost("{id}/approve")]
    public async Task<IActionResult> Approve(int id)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return NotFound();
        if (order.Status != 1) return BadRequest("只有待审批订单可审批");

        order.Status = 2;
        order.ApprovedBy = GetUserId();
        order.ApprovedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(order);
    }

    [HttpPost("{id}/receive")]
    public async Task<IActionResult> Receive(int id)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null) return NotFound();
        if (order.OrderType != 0)
            return BadRequest(new { message = "入库操作仅适用于采购订单" });
        if (order.Status != 2) return BadRequest(new { message = "订单必须先审批" });

        await ProcessInbound(order);
        order.Status = 3; // completed
        await _db.SaveChangesAsync();
        return Ok(new { message = "入库成功" });
    }

    [HttpPost("{id}/return")]
    public async Task<IActionResult> Return(int id)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null) return NotFound();
        if (order.OrderType != 0)
            return BadRequest(new { message = "退货操作仅适用于采购订单" });
        if (order.Status != 3) return BadRequest(new { message = "订单必须先入库" });

        var (success, error) = await ProcessOutbound(order);
        if (!success) return BadRequest(new { message = error });

        order.Status = 4; // returned
        await _db.SaveChangesAsync();
        return Ok(new { message = "退货成功" });
    }

    [HttpPost("{id}/ship")]
    public async Task<IActionResult> Ship(int id)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null) return NotFound();
        if (order.OrderType != 1)
            return BadRequest(new { message = "出库操作仅适用于销售订单" });
        if (order.Status != 2) return BadRequest(new { message = "订单必须先审批" });

        var (success, error) = await ProcessOutbound(order);
        if (!success) return BadRequest(new { message = error });

        order.Status = 3; // shipped
        await _db.SaveChangesAsync();
        return Ok(new { message = "出库成功" });
    }

    [HttpPost("{id}/sales-return")]
    public async Task<IActionResult> SalesReturn(int id)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null) return NotFound();
        if (order.OrderType != 1)
            return BadRequest(new { message = "销售退货仅适用于销售订单" });
        if (order.Status != 3) return BadRequest(new { message = "订单必须先出库" });

        await ProcessInbound(order);
        order.Status = 4; // returned
        await _db.SaveChangesAsync();
        return Ok(new { message = "销售退货成功" });
    }

    // ---- inventory helpers ----

    /// <summary>Ensure inventory records exist for all order items, then increment quantities (ChangeType=0, in).</summary>
    private async Task ProcessInbound(Order order)
    {
        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var invMap = new Dictionary<int, Inventory>();
            foreach (var item in order.Items)
            {
                var inv = await _db.Inventories
                    .FirstOrDefaultAsync(i => i.ProductId == item.ProductId && i.WarehouseId == order.WarehouseId);
                if (inv == null)
                {
                    inv = new Inventory { ProductId = item.ProductId, WarehouseId = order.WarehouseId, Quantity = 0 };
                    _db.Inventories.Add(inv);
                }
                invMap[item.ProductId] = inv;
            }
            await _db.SaveChangesAsync();

            foreach (var item in order.Items)
            {
                var inv = invMap[item.ProductId];
                _db.InventoryLogs.Add(new InventoryLog
                {
                    ProductId = item.ProductId,
                    WarehouseId = order.WarehouseId,
                    OrderId = order.Id,
                    ChangeType = 0,
                    QuantityBefore = inv.Quantity,
                    QuantityChange = item.Quantity,
                    QuantityAfter = inv.Quantity + item.Quantity,
                    CreatedAt = DateTime.UtcNow
                });
                inv.Quantity += item.Quantity;
            }
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /// <summary>Check sufficient stock for all order items, then decrement quantities (ChangeType=1, out).</summary>
    private async Task<(bool success, string? error)> ProcessOutbound(Order order)
    {
        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            foreach (var item in order.Items)
            {
                var inv = await _db.Inventories
                    .FirstOrDefaultAsync(i => i.ProductId == item.ProductId && i.WarehouseId == order.WarehouseId);

                if (inv == null || inv.Quantity < item.Quantity)
                {
                    var pn = item.Product?.Name ?? $"商品#{item.ProductId}";
                    var qty = inv?.Quantity ?? 0;
                    return (false, $"库存不足：{pn}，需要 {item.Quantity}，当前库存 {qty}");
                }

                _db.InventoryLogs.Add(new InventoryLog
                {
                    ProductId = item.ProductId,
                    WarehouseId = order.WarehouseId,
                    OrderId = order.Id,
                    ChangeType = 1,
                    QuantityBefore = inv.Quantity,
                    QuantityChange = item.Quantity,
                    QuantityAfter = inv.Quantity - item.Quantity,
                    CreatedAt = DateTime.UtcNow
                });
                inv.Quantity -= item.Quantity;
            }
            await transaction.CommitAsync();
            return (true, null);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private int GetUserId()
    {
        var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        return claim != null && int.TryParse(claim, out var id) ? id : 0;
    }

    private static async Task<string> GenerateCode(AppDbContext db, int orderType)
    {
        var today = DateTime.UtcNow.ToString("yyyyMMdd");
        var prefix = (orderType == 0 ? "PO" : "SO") + today;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var maxCode = await db.Orders
                .Where(o => o.Code.StartsWith(prefix))
                .OrderByDescending(o => o.Code)
                .Select(o => o.Code)
                .FirstOrDefaultAsync();
            if (maxCode == null) return $"{prefix}001";
            if (!int.TryParse(maxCode.Length > prefix.Length ? maxCode[prefix.Length..] : "0", out int lastSeq))
                lastSeq = 0;
            var seq = lastSeq + 1;
            var newCode = $"{prefix}{seq:D3}";
            if (!await db.Orders.AnyAsync(o => o.Code == newCode))
                return newCode;
        }
        return $"{prefix}{DateTime.UtcNow.Ticks % 1000:D3}";
    }

    [HttpGet("{id}/pdf")]
    public async Task<IActionResult> GetPdf(int id)
    {
        var order = await _db.Orders
            .Include(o => o.Customer)
            .Include(o => o.Items)!.ThenInclude(oi => oi.Product)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return NotFound();

        var doc = Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4); page.Margin(30); page.DefaultTextStyle(x => x.FontSize(11));
            page.Content().Column(col =>
            {
                col.Item().Text(order.OrderType == 0 ? "采购订单" : "销售订单").FontSize(20).Bold().AlignCenter();
                col.Item().Text($"单号: {order.Code}").FontSize(13).AlignCenter();
                col.Item().Text(" ");
                col.Item().Row(row =>
                {
                    row.RelativeItem().Text($"{(order.OrderType == 0 ? "供应商" : "客户")}: {order.Customer?.Name ?? ""}");
                    row.RelativeItem().Text($"日期: {order.CreatedAt:yyyy-MM-dd}");
                });
                col.Item().Text(" ");
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c => { c.ConstantColumn(40); c.RelativeColumn(3); c.ConstantColumn(70); c.ConstantColumn(80); c.ConstantColumn(100); });
                    table.Header(h =>
                    {
                        h.Cell().Border(1).Padding(3).Text("序号");
                        h.Cell().Border(1).Padding(3).Text("商品");
                        h.Cell().Border(1).Padding(3).Text("数量");
                        h.Cell().Border(1).Padding(3).Text("单价");
                        h.Cell().Border(1).Padding(3).Text("金额");
                    });
                    int idx = 0;
                    foreach (var item in order.Items ?? new())
                    {
                        idx++;
                        table.Cell().Border(1).Padding(3).Text(idx.ToString());
                        table.Cell().Border(1).Padding(3).Text(item.Product?.Name ?? "");
                        table.Cell().Border(1).Padding(3).Text(item.Quantity.ToString());
                        table.Cell().Border(1).Padding(3).Text(item.Price.ToString("N2"));
                        table.Cell().Border(1).Padding(3).Text(item.Amount.ToString("N2"));
                    }
                });
                col.Item().AlignRight().Text($"总金额: {order.TotalAmount:N2}").FontSize(14).Bold();
            });
        }));

        var stream = new MemoryStream();
        doc.GeneratePdf(stream); stream.Position = 0;
        return File(stream, "application/pdf", $"{order.Code}.pdf");
    }
}

public class OrderRequest
{
    public int OrderType { get; set; }
    public int CustomerId { get; set; }
    public int? ContractId { get; set; }
    public int WarehouseId { get; set; }
    public List<OrderItemRequest> Items { get; set; } = new();
}

public class OrderItemRequest
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Amount => Quantity * Price;
}
