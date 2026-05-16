using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class SalesOrdersViewModel : ObservableObject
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
    [ObservableProperty] private ObservableCollection<CustomerLiteDto> _customers = new();
    [ObservableProperty] private ObservableCollection<WarehouseLiteDto> _warehouses = new();
    [ObservableProperty] private ObservableCollection<ProductForSaleDto> _products = new();

    // Dropdown selections
    [ObservableProperty] private CustomerLiteDto? _selectedCustomer;
    [ObservableProperty] private WarehouseLiteDto? _selectedWarehouse;
    [ObservableProperty] private ProductForSaleDto? _selectedProduct;

    // Product line inputs
    [ObservableProperty] private decimal _editQuantity = 1;
    [ObservableProperty] private decimal _editPrice;

    // Product lines for edit
    [ObservableProperty] private ObservableCollection<OrderItemEditRequest> _editProductLines = new();
    [ObservableProperty] private OrderItemEditRequest? _selectedProductLine;

    public SalesOrdersViewModel(ApiClient api) { _api = api; }

    // Status-dependent visibility
    public bool CanSubmit => SelectedOrder?.Status == 0;
    public bool CanApprove => SelectedOrder?.Status == 1;
    public bool CanShip => SelectedOrder?.Status == 2;
    public bool CanSalesReturn => SelectedOrder?.Status == 3;

    partial void OnSelectedOrderChanged(OrderDto? value)
    {
        OnPropertyChanged(nameof(CanSubmit));
        OnPropertyChanged(nameof(CanApprove));
        OnPropertyChanged(nameof(CanShip));
        OnPropertyChanged(nameof(CanSalesReturn));
    }

    partial void OnSelectedProductChanged(ProductForSaleDto? value)
    {
        if (value != null)
            EditPrice = value.SalePrice;
    }

    [RelayCommand]
    public async Task Load()
    {
        var list = await _api.GetListAsync<OrderDto>("api/orders?orderType=1");
        Orders = new ObservableCollection<OrderDto>(list);
    }

    [RelayCommand]
    private async Task Search()
    {
        var list = await _api.GetListAsync<OrderDto>("api/orders?orderType=1");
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
        SelectedCustomer = null;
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
            OrderType = 1,
            CustomerId = SelectedOrder.CustomerId,
            ContractId = SelectedOrder.ContractId,
            WarehouseId = SelectedOrder.WarehouseId
        };

        await LoadReferences();

        // Restore dropdown selections
        SelectedCustomer = Customers.FirstOrDefault(s => s.Id == EditOrder.CustomerId);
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
        EditOrder.CustomerId = SelectedCustomer?.Id ?? 0;
        EditOrder.WarehouseId = SelectedWarehouse?.Id ?? 0;
        EditOrder.OrderType = 1;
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
    private async Task Ship()
    {
        if (SelectedOrder == null) return;
        await _api.PostAsync<object>($"api/orders/{SelectedOrder.Id}/ship", new { });
        await Load();
    }

    [RelayCommand]
    private async Task SalesReturn()
    {
        if (SelectedOrder == null) return;
        await _api.PostAsync<object>($"api/orders/{SelectedOrder.Id}/sales-return", new { });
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
        var customers = await _api.GetListAsync<CustomerLiteDto>("api/customers?type=0");
        Customers = new ObservableCollection<CustomerLiteDto>(customers);

        var warehouses = await _api.GetListAsync<WarehouseLiteDto>("api/warehouses");
        Warehouses = new ObservableCollection<WarehouseLiteDto>(warehouses);

        var products = await _api.GetListAsync<ProductForSaleDto>("api/products");
        Products = new ObservableCollection<ProductForSaleDto>(products);
    }
}

// View-specific DTOs

public class ProductForSaleDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Spec { get; set; } = "";
    public decimal SalePrice { get; set; }

    public override bool Equals(object? obj) =>
        obj is ProductForSaleDto other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}
