namespace JxcClient.ViewModels;

// Shared DTOs used by both PurchaseOrders and SalesOrders ViewModels

public class OrderDto
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public int OrderType { get; set; }
    public int CustomerId { get; set; }
    public CustomerRefDto? Customer { get; set; }
    public int? ContractId { get; set; }
    public int WarehouseId { get; set; }
    public WarehouseRefDto? Warehouse { get; set; }
    public decimal TotalAmount { get; set; }
    public int Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<OrderItemDto> Items { get; set; } = new();

    public string CustomerName => Customer?.Name ?? "";
    public string WarehouseName => Warehouse?.Name ?? "";
    public string StatusDisplay => Status switch
    {
        0 => "Draft",
        1 => "Pending",
        2 => "Approved",
        3 => OrderType == 1 ? "Shipped" : "Received",
        4 => OrderType == 1 ? "SalesReturned" : "Returned",
        _ => "Unknown"
    };
}

public class CustomerRefDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class WarehouseRefDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class OrderItemDto
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public ProductRefDto? Product { get; set; }
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Amount { get; set; }
    public string ProductName => Product?.Name ?? "";
}

public class ProductRefDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class OrderEditRequest
{
    public int Id { get; set; }
    public int OrderType { get; set; }
    public int CustomerId { get; set; }
    public int? ContractId { get; set; }
    public int WarehouseId { get; set; }
    public decimal TotalAmount { get; set; }
    public List<OrderItemEditRequest> Items { get; set; } = new();
}

public class OrderItemEditRequest
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Amount { get; set; }
}

public class WarehouseLiteDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    public override bool Equals(object? obj) =>
        obj is WarehouseLiteDto other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}

public class CustomerLiteDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    public override bool Equals(object? obj) =>
        obj is CustomerLiteDto other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}
