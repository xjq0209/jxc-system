using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class StockChecksViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private ObservableCollection<StockCheckDto> _checks = new();
    [ObservableProperty] private StockCheckDto? _selectedCheck;
    [ObservableProperty] private ObservableCollection<StockCheckItemDto> _detailItems = new();
    [ObservableProperty] private bool _isDetailOpen;
    [ObservableProperty] private string _detailTitle = "";
    [ObservableProperty] private ObservableCollection<WarehouseLiteDto> _storageWarehouses = new();
    [ObservableProperty] private WarehouseLiteDto? _selectedStorageWarehouse;
    [ObservableProperty] private bool _isAddOpen;

    public StockChecksViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    public async Task Load()
    {
        var list = await _api.GetPaginatedListAsync<StockCheckDto>("api/stock-checks");
        Checks = new ObservableCollection<StockCheckDto>(list);
    }

    [RelayCommand]
    private async Task OpenAdd()
    {
        var warehouses = await _api.GetListAsync<WarehouseLiteDto>("api/warehouses");
        StorageWarehouses = new ObservableCollection<WarehouseLiteDto>(warehouses);
        SelectedStorageWarehouse = null;
        IsAddOpen = true;
    }

    [RelayCommand]
    private async Task ConfirmAdd()
    {
        if (SelectedStorageWarehouse == null) return;
        await _api.PostAsync<StockCheckDto>("api/stock-checks", new { WarehouseId = SelectedStorageWarehouse.Id });
        IsAddOpen = false;
        await Load();
    }

    [RelayCommand] private void CancelAdd() => IsAddOpen = false;

    [RelayCommand]
    private async Task ViewDetail()
    {
        if (SelectedCheck == null) return;
        var detail = await _api.GetAsync<StockCheckDetailDto>($"api/stock-checks/{SelectedCheck.Id}");
        if (detail != null)
        {
            DetailItems = new ObservableCollection<StockCheckItemDto>(detail.Items ?? new());
            DetailTitle = $"盘点 #{SelectedCheck.Code}";
            IsDetailOpen = true;
        }
    }

    [RelayCommand]
    private async Task SaveDetail()
    {
        if (SelectedCheck == null) return;
        await _api.PutAsync($"api/stock-checks/{SelectedCheck.Id}", new { Items = DetailItems.Select(i => new { i.Id, i.ActualQuantity }).ToList() });
        IsDetailOpen = false;
        await Load();
    }

    [RelayCommand] private void CancelDetail() => IsDetailOpen = false;
    [RelayCommand] private void Cancel() { IsDetailOpen = false; IsAddOpen = false; }

    [RelayCommand]
    private async Task Delete()
    {
        if (SelectedCheck == null) return;
        await _api.DeleteAsync($"api/stock-checks/{SelectedCheck.Id}");
        await Load();
    }
}

public class StockCheckDto
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public int Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string StatusDisplay => Status switch { 0 => "盘点中", 1 => "已完成", _ => "未知" };
}

public class StockCheckDetailDto
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public int Status { get; set; }
    public List<StockCheckItemDto>? Items { get; set; }
}

public class StockCheckItemDto
{
    public int Id { get; set; }
    public int StockCheckId { get; set; }
    public int ProductId { get; set; }
    public StockCheckProductRef? Product { get; set; }
    public decimal BookQuantity { get; set; }
    public decimal ActualQuantity { get; set; }
    public decimal Difference => ActualQuantity - BookQuantity;
}

public class StockCheckProductRef
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Spec { get; set; } = "";
}
