using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class ProductsViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private string _statusMessage = "";

    [ObservableProperty] private ObservableCollection<ProductDto> _products = new();
    [ObservableProperty] private ProductDto? _selectedProduct;
    [ObservableProperty] private ProductDto _editProduct = new();
    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private string _searchKeyword = "";

    public ProductsViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    public async Task Load()
    {
        var list = await _api.GetPaginatedListAsync<ProductDto>("api/products");
        Products = new ObservableCollection<ProductDto>(list);
    }

    [RelayCommand]
    private async Task Search()
    {
        var list = await _api.GetPaginatedListAsync<ProductDto>(
            $"api/products?keyword={Uri.EscapeDataString(SearchKeyword)}");
        Products = new ObservableCollection<ProductDto>(list);
    }

    [RelayCommand]
    private void Add()
    {
        EditProduct = new ProductDto();
        IsEditing = true;
    }

    [RelayCommand]
    private void Edit()
    {
        if (SelectedProduct == null) return;
        EditProduct = new ProductDto
        {
            Id = SelectedProduct.Id,
            Code = SelectedProduct.Code,
            Name = SelectedProduct.Name,
            Spec = SelectedProduct.Spec,
            Unit = SelectedProduct.Unit,
            Barcode = SelectedProduct.Barcode,
            PurchasePrice = SelectedProduct.PurchasePrice,
            SalePrice = SelectedProduct.SalePrice,
            MinStock = SelectedProduct.MinStock,
            MaxStock = SelectedProduct.MaxStock
        };
        IsEditing = true;
    }

    [RelayCommand]
    private async Task Save()
    {
        try
        {
            if (EditProduct.Id == 0)
                await _api.PostAsync<ProductDto>("api/products", EditProduct);
            else
                await _api.PutAsync($"api/products/{EditProduct.Id}", EditProduct);
            IsEditing = false;
            await Load();
        }
        catch (Exception ex)
        {
            StatusMessage = $"保存失败: {ex.Message}";
            System.Windows.MessageBox.Show($"保存失败: {ex.Message}", "错误",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private void Cancel() => IsEditing = false;

    [RelayCommand]
    private async Task Delete()
    {
        if (SelectedProduct == null) return;
        var result = System.Windows.MessageBox.Show($"确定要删除商品「{SelectedProduct.Name}」吗？", "确认删除", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
        if (result != System.Windows.MessageBoxResult.Yes) return;
        try { await _api.DeleteAsync($"api/products/{SelectedProduct.Id}"); await Load(); }
        catch (Exception ex) { System.Windows.MessageBox.Show($"删除失败: {ex.Message}", "错误", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning); }
    }
}

public class ProductDto
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Spec { get; set; } = "";
    public string Unit { get; set; } = "";
    public string Barcode { get; set; } = "";
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal MinStock { get; set; }
    public decimal MaxStock { get; set; }
}
