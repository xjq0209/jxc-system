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
        0 => "草稿",
        1 => "待审批",
        2 => "已审批",
        3 => OrderType == 1 ? "已出库" : "已入库",
        4 => OrderType == 1 ? "已退货" : "已退货",
        _ => "未知"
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

public class OrderItemEditRequest : System.ComponentModel.INotifyPropertyChanged
{
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    private int _productId;
    public int ProductId
    {
        get => _productId;
        set { _productId = value; OnPropertyChanged(); }
    }

    private string _productName = "";
    public string ProductName
    {
        get => _productName;
        set { _productName = value; OnPropertyChanged(); }
    }

    private decimal _quantity;
    public decimal Quantity
    {
        get => _quantity;
        set { _quantity = value; RecalcAmount(); OnPropertyChanged(); }
    }

    private decimal _price;
    public decimal Price
    {
        get => _price;
        set { _price = value; RecalcAmount(); OnPropertyChanged(); }
    }

    private decimal _amount;
    public decimal Amount
    {
        get => _amount;
        private set { _amount = value; OnPropertyChanged(); }
    }

    private void RecalcAmount() { Amount = Quantity * Price; }
    private void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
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

public class ProductLiteDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Spec { get; set; } = "";
    public decimal SalePrice { get; set; }
    public decimal PurchasePrice { get; set; }

    public decimal Price => SalePrice;

    public override bool Equals(object? obj) =>
        obj is ProductLiteDto other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}
