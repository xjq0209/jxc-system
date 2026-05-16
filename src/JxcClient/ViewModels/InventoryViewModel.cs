using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class InventoryViewModel : ObservableObject
{
    private readonly ApiClient _api;

    // Stock tab
    [ObservableProperty] private ObservableCollection<InventoryDto> _stocks = new();
    [ObservableProperty] private InventoryDto? _selectedStock;
    [ObservableProperty] private string _searchKeyword = "";
    [ObservableProperty] private int? _filterWarehouseId;
    [ObservableProperty] private bool _lowStockOnly;

    // Logs tab
    [ObservableProperty] private ObservableCollection<InventoryLogDto> _logs = new();
    [ObservableProperty] private DateTime? _logStartDate;
    [ObservableProperty] private DateTime? _logEndDate;
    [ObservableProperty] private string _logProductFilter = "";

    // Transfer tab
    [ObservableProperty] private ObservableCollection<ProductLiteDto> _transferProducts = new();
    [ObservableProperty] private ObservableCollection<WarehouseLiteDto> _transferWarehouses = new();
    [ObservableProperty] private ProductLiteDto? _transferSelectedProduct;
    [ObservableProperty] private WarehouseLiteDto? _transferFromWarehouse;
    [ObservableProperty] private WarehouseLiteDto? _transferToWarehouse;
    [ObservableProperty] private decimal _transferQuantity = 1;
    [ObservableProperty] private string _transferMessage = "";

    public InventoryViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    public async Task Load()
    {
        var list = await _api.GetListAsync<InventoryDto>("api/inventory");
        Stocks = new ObservableCollection<InventoryDto>(list);
        await LoadTransferReferences();
    }

    [RelayCommand]
    private async Task Search()
    {
        var url = $"api/inventory?keyword={Uri.EscapeDataString(SearchKeyword)}";
        if (FilterWarehouseId.HasValue)
            url += $"&warehouseId={FilterWarehouseId.Value}";
        if (LowStockOnly)
            url += "&lowStock=true";
        var list = await _api.GetListAsync<InventoryDto>(url);
        Stocks = new ObservableCollection<InventoryDto>(list);
    }

    [RelayCommand]
    private async Task LoadLogs()
    {
        var url = "api/inventory/logs";
        var parts = new List<string>();
        if (LogStartDate.HasValue)
            parts.Add($"startDate={LogStartDate.Value:yyyy-MM-dd}");
        if (LogEndDate.HasValue)
            parts.Add($"endDate={LogEndDate.Value:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(LogProductFilter))
            parts.Add($"keyword={Uri.EscapeDataString(LogProductFilter)}");
        if (parts.Count > 0)
            url += "?" + string.Join("&", parts);
        var list = await _api.GetListAsync<InventoryLogDto>(url);
        Logs = new ObservableCollection<InventoryLogDto>(list);
    }

    [RelayCommand]
    private async Task Transfer()
    {
        if (TransferSelectedProduct == null || TransferFromWarehouse == null || TransferToWarehouse == null)
        {
            TransferMessage = "Please select product and both warehouses.";
            return;
        }
        if (TransferFromWarehouse.Id == TransferToWarehouse.Id)
        {
            TransferMessage = "From and To warehouses must be different.";
            return;
        }
        if (TransferQuantity <= 0)
        {
            TransferMessage = "Quantity must be positive.";
            return;
        }

        try
        {
            await _api.PostAsync<object>("api/inventory/transfer", new
            {
                ProductId = TransferSelectedProduct.Id,
                FromWarehouseId = TransferFromWarehouse.Id,
                ToWarehouseId = TransferToWarehouse.Id,
                Quantity = TransferQuantity
            });
            TransferMessage = "Transfer successful!";
            await Load();
        }
        catch (Exception ex)
        {
            TransferMessage = $"Transfer failed: {ex.Message}";
        }
    }

    public async Task LoadTransferReferences()
    {
        var products = await _api.GetListAsync<ProductLiteDto>("api/products");
        TransferProducts = new ObservableCollection<ProductLiteDto>(products);

        var warehouses = await _api.GetListAsync<WarehouseLiteDto>("api/warehouses");
        TransferWarehouses = new ObservableCollection<WarehouseLiteDto>(warehouses);
    }
}

// DTOs

public class InventoryDto
{
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string Spec { get; set; } = "";
    public string Unit { get; set; } = "";
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal MinStock { get; set; }
    public decimal MaxStock { get; set; }
    public bool IsLowStock => Quantity < MinStock;
}

public class InventoryLogDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int FromWarehouseId { get; set; }
    public string FromWarehouseName { get; set; } = "";
    public int ToWarehouseId { get; set; }
    public string ToWarehouseName { get; set; } = "";
    public decimal Quantity { get; set; }
    public int Type { get; set; }
    public string Remark { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string TypeDisplay => Type switch
    {
        0 => "In",
        1 => "Out",
        2 => "Transfer",
        3 => "Adjust",
        _ => "Unknown"
    };
}


