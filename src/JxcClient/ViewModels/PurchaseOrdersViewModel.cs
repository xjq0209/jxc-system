using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class PurchaseOrdersViewModel : ObservableObject
{
    private readonly ApiClient _api;

    // List
    [ObservableProperty] private ObservableCollection<OrderDto> _orders = new();
    [ObservableProperty] private OrderDto? _selectedOrder;
    [ObservableProperty] private string _searchKeyword = "";

    // Edit form
    [ObservableProperty] private OrderEditRequest _editOrder = new();
    [ObservableProperty] private bool _isEditing;

    // Dropdown data
    [ObservableProperty] private ObservableCollection<SupplierLiteDto> _suppliers = new();
    [ObservableProperty] private ObservableCollection<WarehouseLiteDto> _warehouses = new();
    [ObservableProperty] private ObservableCollection<ProductForPurchaseDto> _products = new();

    // Dropdown selections
    [ObservableProperty] private SupplierLiteDto? _selectedSupplier;
    [ObservableProperty] private WarehouseLiteDto? _selectedWarehouse;
    [ObservableProperty] private ProductForPurchaseDto? _selectedProduct;

    // Product line inputs
    [ObservableProperty] private decimal _editQuantity = 1;
    [ObservableProperty] private decimal _editPrice;

    // Product lines for edit
    [ObservableProperty] private ObservableCollection<OrderItemEditRequest> _editProductLines = new();
    [ObservableProperty] private OrderItemEditRequest? _selectedProductLine;

    public PurchaseOrdersViewModel(ApiClient api) { _api = api; }

    // Status-dependent visibility
    public bool CanSubmit => SelectedOrder?.Status == 0;
    public bool CanApprove => SelectedOrder?.Status == 1;
    public bool CanReceive => SelectedOrder?.Status == 2;
    public bool CanReturn => SelectedOrder?.Status == 3;

    partial void OnSelectedOrderChanged(OrderDto? value)
    {
        OnPropertyChanged(nameof(CanSubmit));
        OnPropertyChanged(nameof(CanApprove));
        OnPropertyChanged(nameof(CanReceive));
        OnPropertyChanged(nameof(CanReturn));
    }

    partial void OnSelectedProductChanged(ProductForPurchaseDto? value)
    {
        if (value != null)
            EditPrice = value.PurchasePrice;
    }

    [RelayCommand]
    public async Task Load()
    {
        var list = await _api.GetListAsync<OrderDto>("api/orders?orderType=0");
        Orders = new ObservableCollection<OrderDto>(list);
    }

    [RelayCommand]
    private async Task Search()
    {
        var list = await _api.GetListAsync<OrderDto>("api/orders?orderType=0");
        if (!string.IsNullOrWhiteSpace(SearchKeyword))
        {
            list = list.Where(o =>
                (o.Code?.Contains(SearchKeyword, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (o.CustomerName?.Contains(SearchKeyword, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (o.WarehouseName?.Contains(SearchKeyword, StringComparison.OrdinalIgnoreCase) ?? false)
            ).ToList();
        }
        Orders = new ObservableCollection<OrderDto>(list);
    }

    [RelayCommand]
    private async Task Add()
    {
        EditOrder = new OrderEditRequest();
        EditProductLines = new ObservableCollection<OrderItemEditRequest>();
        SelectedSupplier = null;
        SelectedWarehouse = null;
        SelectedProduct = null;
        EditQuantity = 1;
        EditPrice = 0;
        await LoadReferences();
        IsEditing = true;
    }

    [RelayCommand]
    private async Task Edit()
    {
        if (SelectedOrder == null) return;

        EditOrder = new OrderEditRequest
        {
            OrderType = 0,
            CustomerId = SelectedOrder.CustomerId,
            ContractId = SelectedOrder.ContractId,
            WarehouseId = SelectedOrder.WarehouseId
        };

        await LoadReferences();

        // Restore dropdown selections
        SelectedSupplier = Suppliers.FirstOrDefault(s => s.Id == EditOrder.CustomerId);
        SelectedWarehouse = Warehouses.FirstOrDefault(w => w.Id == EditOrder.WarehouseId);

        // Convert order items to edit lines
        EditProductLines = new ObservableCollection<OrderItemEditRequest>(
            SelectedOrder.Items?.Select(i => new OrderItemEditRequest
            {
                ProductId = i.ProductId,
                Quantity = i.Quantity,
                Price = i.Price,
                Amount = i.Amount
            }) ?? Array.Empty<OrderItemEditRequest>()
        );

        IsEditing = true;
    }

    [RelayCommand]
    private async Task Save()
    {
        // Sync dropdown selections to edit DTO
        EditOrder.CustomerId = SelectedSupplier?.Id ?? 0;
        EditOrder.WarehouseId = SelectedWarehouse?.Id ?? 0;
        EditOrder.OrderType = 0;
        EditOrder.Items = EditProductLines.ToList();

        if (EditOrder.Id == 0)
            await _api.PostAsync<OrderDto>("api/orders", EditOrder);
        else
            await _api.PutAsync($"api/orders/{EditOrder.Id}", EditOrder);

        IsEditing = false;
        await Load();
    }

    [RelayCommand]
    private void Cancel()
    {
        IsEditing = false;
    }

    [RelayCommand]
    private async Task Delete()
    {
        if (SelectedOrder == null) return;
        await _api.DeleteAsync($"api/orders/{SelectedOrder.Id}");
        await Load();
    }

    [RelayCommand]
    private async Task Submit()
    {
        if (SelectedOrder == null) return;
        await _api.PostAsync<object>($"api/orders/{SelectedOrder.Id}/submit", new { });
        await Load();
    }

    [RelayCommand]
    private async Task Approve()
    {
        if (SelectedOrder == null) return;
        await _api.PostAsync<object>($"api/orders/{SelectedOrder.Id}/approve", new { });
        await Load();
    }

    [RelayCommand]
    private async Task Receive()
    {
        if (SelectedOrder == null) return;
        await _api.PostAsync<object>($"api/orders/{SelectedOrder.Id}/receive", new { });
        await Load();
    }

    [RelayCommand]
    private async Task Return()
    {
        if (SelectedOrder == null) return;
        await _api.PostAsync<object>($"api/orders/{SelectedOrder.Id}/return", new { });
        await Load();
    }

    [RelayCommand]
    private void AddProductLine()
    {
        if (SelectedProduct == null) return;

        var existing = EditProductLines.FirstOrDefault(p => p.ProductId == SelectedProduct.Id);
        if (existing != null)
        {
            existing.Quantity += EditQuantity;
            existing.Amount = existing.Quantity * existing.Price;
        }
        else
        {
            var line = new OrderItemEditRequest
            {
                ProductId = SelectedProduct.Id,
                Quantity = EditQuantity,
                Price = EditPrice,
                Amount = EditQuantity * EditPrice
            };
            EditProductLines.Add(line);
        }

        RecalculateTotalAmount();
        OnPropertyChanged(nameof(EditProductLines));
    }

    [RelayCommand]
    private void RemoveProductLine()
    {
        if (SelectedProductLine == null) return;
        EditProductLines.Remove(SelectedProductLine);
        RecalculateTotalAmount();
        OnPropertyChanged(nameof(EditProductLines));
    }

    private void RecalculateTotalAmount()
    {
        foreach (var line in EditProductLines)
            line.Amount = line.Quantity * line.Price;
        EditOrder.TotalAmount = EditProductLines.Sum(l => l.Amount);
    }

    [RelayCommand]
    private async Task LoadReferences()
    {
        var suppliers = await _api.GetListAsync<SupplierLiteDto>("api/customers?type=1");
        Suppliers = new ObservableCollection<SupplierLiteDto>(suppliers);

        var warehouses = await _api.GetListAsync<WarehouseLiteDto>("api/warehouses");
        Warehouses = new ObservableCollection<WarehouseLiteDto>(warehouses);

        var products = await _api.GetListAsync<ProductForPurchaseDto>("api/products");
        Products = new ObservableCollection<ProductForPurchaseDto>(products);
    }
}

// DTOs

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
        3 => "Received",
        4 => "Returned",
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

public class SupplierLiteDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    public override bool Equals(object? obj) =>
        obj is SupplierLiteDto other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}

public class WarehouseLiteDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    public override bool Equals(object? obj) =>
        obj is WarehouseLiteDto other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}

public class ProductForPurchaseDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Spec { get; set; } = "";
    public decimal PurchasePrice { get; set; }

    public override bool Equals(object? obj) =>
        obj is ProductForPurchaseDto other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}
