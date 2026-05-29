using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class SuppliersViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private ObservableCollection<CustomerDto> _suppliers = new();
    [ObservableProperty] private CustomerDto? _selectedSupplier;
    [ObservableProperty] private CustomerDto _editSupplier = new();
    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private string _searchKeyword = "";

    public SuppliersViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    public async Task Load()
    {
        var list = await _api.GetPaginatedListAsync<CustomerDto>("api/customers?type=1");
        Suppliers = new ObservableCollection<CustomerDto>(list);
    }

    [RelayCommand]
    private async Task Search()
    {
        var url = $"api/customers?type=1&keyword={Uri.EscapeDataString(SearchKeyword)}";
        var list = await _api.GetPaginatedListAsync<CustomerDto>(url);
        Suppliers = new ObservableCollection<CustomerDto>(list);
    }

    [RelayCommand] private void Add() { EditSupplier = new CustomerDto { Type = 1 }; IsEditing = true; }

    [RelayCommand]
    private void Edit()
    {
        if (SelectedSupplier == null) return;
        EditSupplier = new CustomerDto { Id = SelectedSupplier.Id, Type = 1, Code = SelectedSupplier.Code, Name = SelectedSupplier.Name, TaxNo = SelectedSupplier.TaxNo, Contact = SelectedSupplier.Contact, Phone = SelectedSupplier.Phone, Address = SelectedSupplier.Address, BankName = SelectedSupplier.BankName, BankAccount = SelectedSupplier.BankAccount };
        IsEditing = true;
    }

    [RelayCommand]
    private async Task Save()
    {
        try
        {
            if (EditSupplier.Id == 0) await _api.PostAsync<CustomerDto>("api/customers", EditSupplier);
            else await _api.PutAsync($"api/customers/{EditSupplier.Id}", EditSupplier);
            IsEditing = false; await Load();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"保存失败: {ex.Message}", "错误",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
        }
    }

    [RelayCommand] private void Cancel() => IsEditing = false;

    [RelayCommand]
    private async Task Delete()
    {
        if (SelectedSupplier == null) return;
        var result = System.Windows.MessageBox.Show($"确定要删除供应商「{SelectedSupplier.Name}」吗？", "确认删除", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
        if (result != System.Windows.MessageBoxResult.Yes) return;
        try
        {
            await _api.DeleteAsync($"api/customers/{SelectedSupplier.Id}");
            await Load();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"删除失败: {ex.Message}", "错误",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
        }
    }
}
