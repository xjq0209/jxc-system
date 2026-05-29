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

    // Filtering — simple string collections, default "全部"
    public static List<string> YearList { get; } = PurchaseOrdersViewModel.YearList;
    public static List<string> MonthList { get; } = PurchaseOrdersViewModel.MonthList;
    [ObservableProperty] private string _selectedYear = "全部";
    [ObservableProperty] private string _selectedMonth = "全部";

    public ObservableCollection<KeyValuePair<int?, string>> Statuses { get; } = new()
    {
        new(null, "全部状态"), new(0, "草稿"), new(1, "待审批"), new(2, "已审批"), new(3, "已出库"), new(4, "已退货")
    };
    [ObservableProperty] private KeyValuePair<int?, string> _selectedStatus = new(null, "全部状态");

    // Edit form
    [ObservableProperty] private OrderEditRequest _editOrder = new();
    [ObservableProperty] private decimal _editTotalAmount;
    [ObservableProperty] private bool _isEditing;

    // Dropdown data
    [ObservableProperty] private ObservableCollection<CustomerLiteDto> _customers = new();
    [ObservableProperty] private ObservableCollection<WarehouseLiteDto> _warehouses = new();
    [ObservableProperty] private ObservableCollection<ProductLiteDto> _products = new();

    // Dropdown selections
    [ObservableProperty] private CustomerLiteDto? _selectedCustomer;
    [ObservableProperty] private WarehouseLiteDto? _selectedWarehouse;
    [ObservableProperty] private ProductLiteDto? _selectedProduct;

    // Product line inputs
    [ObservableProperty] private decimal _editQuantity = 1;
    [ObservableProperty] private decimal _editPrice;

    // Product lines for edit
    [ObservableProperty] private ObservableCollection<OrderItemEditRequest> _editProductLines = new();
    [ObservableProperty] private OrderItemEditRequest? _selectedProductLine;

    public SalesOrdersViewModel(ApiClient api) { _api = api; }

    // Status-dependent visibility
    public bool CanDelete => SelectedOrder != null && SelectedOrder.Status == 0;
    public bool CanSubmit => SelectedOrder?.Status == 0;
    public bool CanApprove => SelectedOrder?.Status == 1;
    public bool CanShip => SelectedOrder?.Status == 2;
    public bool CanSalesReturn => SelectedOrder?.Status == 3;

    partial void OnSelectedYearChanged(string value) => LoadCommand.Execute(null);
    partial void OnSelectedMonthChanged(string value) => LoadCommand.Execute(null);
    partial void OnSelectedStatusChanged(KeyValuePair<int?, string> value) => LoadCommand.Execute(null);

    partial void OnSelectedOrderChanged(OrderDto? value)
    {
        OnPropertyChanged(nameof(CanDelete));
        OnPropertyChanged(nameof(CanSubmit));
        OnPropertyChanged(nameof(CanApprove));
        OnPropertyChanged(nameof(CanShip));
        OnPropertyChanged(nameof(CanSalesReturn));
    }

    public decimal EditAmount => EditQuantity * EditPrice;

    partial void OnEditQuantityChanged(decimal value) => OnPropertyChanged(nameof(EditAmount));
    partial void OnEditPriceChanged(decimal value) => OnPropertyChanged(nameof(EditAmount));

    partial void OnSelectedProductChanged(ProductLiteDto? value)
    {
        if (value != null)
            EditPrice = value.SalePrice;
    }

    [RelayCommand]
    public async Task Load()
    {
        var url = "api/orders?orderType=1";
        if (SelectedYear != "全部") url += $"&year={SelectedYear}";
        if (SelectedMonth != "全部") url += $"&month={SelectedMonth}";
        if (SelectedStatus.Key != null) url += $"&status={SelectedStatus.Key}";
        var list = await _api.GetPaginatedListAsync<OrderDto>(url);
        Orders = new ObservableCollection<OrderDto>(list);
    }

    [RelayCommand]
    private async Task Search()
    {
        var list = await _api.GetPaginatedListAsync<OrderDto>("api/orders?orderType=1");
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
        try
        {
            EditOrder = new OrderEditRequest();
            EditProductLines = new ObservableCollection<OrderItemEditRequest>();
            SubscribeProductLines();
            SelectedCustomer = null;
            SelectedWarehouse = null;
            SelectedProduct = null;
            EditQuantity = 1;
            EditPrice = 0;
            await LoadReferences();
            IsEditing = true;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show("加载商品失败: " + ex.Message, "错误",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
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
                Price = i.Price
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
        EditOrder.TotalAmount = EditTotalAmount;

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
    private async Task PrintPdf()
    {
        if (SelectedOrder == null) return;
        try
        {
            var bytes = await _api.GetByteArrayAsync($"api/orders/{SelectedOrder.Id}/pdf");
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{SelectedOrder.Code}.pdf");
            await System.IO.File.WriteAllBytesAsync(path, bytes);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"生成PDF失败: {ex.Message}", "错误",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private void AddProductLine()
    {
        if (SelectedProduct == null) return;

        var existing = EditProductLines.FirstOrDefault(p => p.ProductId == SelectedProduct.Id);
        if (existing != null)
        {
            existing.Quantity += EditQuantity;
        }
        else
        {
            var line = new OrderItemEditRequest
            {
                ProductId = SelectedProduct.Id,
                ProductName = SelectedProduct.Name,
                Price = EditPrice,
                Quantity = EditQuantity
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
        EditTotalAmount = EditProductLines.Sum(l => l.Amount);
    }

    private void SubscribeProductLines()
    {
        void OnLineAmountChanged(object? s, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(OrderItemEditRequest.Amount))
                RecalculateTotalAmount();
        }
        EditProductLines.CollectionChanged += (_, e) =>
        {
            if (e.NewItems != null)
                foreach (OrderItemEditRequest item in e.NewItems)
                    item.PropertyChanged += OnLineAmountChanged;
            if (e.OldItems != null)
                foreach (OrderItemEditRequest item in e.OldItems)
                    item.PropertyChanged -= OnLineAmountChanged;
            RecalculateTotalAmount();
        };
    }

    [RelayCommand]
    private async Task LoadReferences()
    {
        var customers = await _api.GetPaginatedListAsync<CustomerLiteDto>("api/customers?type=0&pageSize=200");
        Customers = new ObservableCollection<CustomerLiteDto>(customers);

        var warehouses = await _api.GetListAsync<WarehouseLiteDto>("api/warehouses");
        Warehouses = new ObservableCollection<WarehouseLiteDto>(warehouses);

        var products = await _api.GetPaginatedListAsync<ProductLiteDto>("api/products?pageSize=200");
        Products = new ObservableCollection<ProductLiteDto>(products);
    }
}
