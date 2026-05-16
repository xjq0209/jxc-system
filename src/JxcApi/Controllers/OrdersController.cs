using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;
using JxcApi.Models;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _db;
    public OrdersController(AppDbContext db) { _db = db; }

    [HttpGet]
    public async Task<List<Order>> GetAll([FromQuery] int? orderType)
    {
        var query = _db.Orders
            .Include(o => o.Customer)
            .Include(o => o.Warehouse)
            .Include(o => o.Items)!
                .ThenInclude(i => i.Product)
            .AsQueryable();

        if (orderType.HasValue)
            query = query.Where(o => o.OrderType == orderType.Value);

        return await query.OrderByDescending(o => o.Id).ToListAsync();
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
        var order = new Order
        {
            OrderType = req.OrderType,
            CustomerId = req.CustomerId,
            ContractId = req.ContractId,
            WarehouseId = req.WarehouseId,
            Status = 0,
            CreatedBy = 0,
            CreatedAt = DateTime.UtcNow,
            Items = req.Items.Select(i => new OrderItem
            {
                ProductId = i.ProductId,
                Quantity = i.Quantity,
                Price = i.Price,
                Amount = i.Amount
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
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null) return NotFound();
        if (order.Status != 0) return BadRequest("Only draft orders can be edited");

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
            Amount = i.Amount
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
        if (order.Status != 0) return BadRequest("Only draft orders can be deleted");

        _db.Orders.Remove(order);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("{id}/submit")]
    public async Task<IActionResult> Submit(int id)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return NotFound();
        if (order.Status != 0) return BadRequest("Only draft orders can be submitted");

        order.Status = 1;
        await _db.SaveChangesAsync();
        return Ok(order);
    }

    [HttpPost("{id}/approve")]
    public async Task<IActionResult> Approve(int id)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return NotFound();
        if (order.Status != 1) return BadRequest("Only pending orders can be approved");

        order.Status = 2;
        order.ApprovedBy = 0;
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
        if (order.Status != 2) return BadRequest(new { message = "Order must be approved first" });

        // Phase 1: ensure all Inventory records exist
        foreach (var item in order.Items)
        {
            var inv = await _db.Inventories
                .FirstOrDefaultAsync(i => i.ProductId == item.ProductId && i.WarehouseId == order.WarehouseId);

            if (inv == null)
            {
                inv = new Inventory
                {
                    ProductId = item.ProductId,
                    WarehouseId = order.WarehouseId,
                    Quantity = 0
                };
                _db.Inventories.Add(inv);
            }
        }
        await _db.SaveChangesAsync(); // single save for all new Inventory records

        // Phase 2: create InventoryLog entries and update quantities
        foreach (var item in order.Items)
        {
            var inv = await _db.Inventories
                .FirstAsync(i => i.ProductId == item.ProductId && i.WarehouseId == order.WarehouseId);

            var log = new InventoryLog
            {
                ProductId = item.ProductId,
                WarehouseId = order.WarehouseId,
                OrderId = order.Id,
                ChangeType = 0, // in
                QuantityBefore = inv.Quantity,
                QuantityChange = item.Quantity,
                QuantityAfter = inv.Quantity + item.Quantity,
                CreatedAt = DateTime.UtcNow
            };

            inv.Quantity += item.Quantity;
            _db.InventoryLogs.Add(log);
        }

        order.Status = 3; // completed
        await _db.SaveChangesAsync();
        return Ok(new { message = "Received successfully" });
    }

    [HttpPost("{id}/return")]
    public async Task<IActionResult> Return(int id)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null) return NotFound();
        if (order.Status != 3) return BadRequest(new { message = "Order must be received first" });

        foreach (var item in order.Items)
        {
            var inv = await _db.Inventories
                .FirstOrDefaultAsync(i => i.ProductId == item.ProductId && i.WarehouseId == order.WarehouseId);

            if (inv == null || inv.Quantity < item.Quantity)
                return BadRequest(new { message = $"Insufficient stock for product {item.ProductId}" });

            var log = new InventoryLog
            {
                ProductId = item.ProductId,
                WarehouseId = order.WarehouseId,
                OrderId = order.Id,
                ChangeType = 1, // out
                QuantityBefore = inv.Quantity,
                QuantityChange = item.Quantity,
                QuantityAfter = inv.Quantity - item.Quantity,
                CreatedAt = DateTime.UtcNow
            };

            inv.Quantity -= item.Quantity;
            _db.InventoryLogs.Add(log);
        }

        order.Status = 4; // returned
        await _db.SaveChangesAsync();
        return Ok(new { message = "Returned successfully" });
    }

    private static async Task<string> GenerateCode(AppDbContext db, int orderType)
    {
        var today = DateTime.UtcNow.ToString("yyyyMMdd");
        var prefix = (orderType == 0 ? "PO" : "SO") + today;
        var maxCode = await db.Orders
            .Where(o => o.Code.StartsWith(prefix))
            .OrderByDescending(o => o.Code)
            .Select(o => o.Code)
            .FirstOrDefaultAsync();
        if (maxCode == null) return $"{prefix}001";
        var seq = int.Parse(maxCode.Substring(10)) + 1;
        return $"{prefix}{seq:D3}";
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
