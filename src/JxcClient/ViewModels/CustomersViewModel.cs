using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class CustomersViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private string _statusMessage = "";

    [ObservableProperty] private ObservableCollection<CustomerDto> _customers = new();
    [ObservableProperty] private CustomerDto? _selectedCustomer;
    [ObservableProperty] private CustomerDto _editCustomer = new();
    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private string _searchKeyword = "";

    public CustomersViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    public async Task Load()
    {
        var list = await _api.GetPaginatedListAsync<CustomerDto>("api/customers?type=0");
        Customers = new ObservableCollection<CustomerDto>(list);
    }

    [RelayCommand]
    private async Task Search()
    {
        var url = $"api/customers?type=0&keyword={Uri.EscapeDataString(SearchKeyword)}";
        var list = await _api.GetPaginatedListAsync<CustomerDto>(url);
        Customers = new ObservableCollection<CustomerDto>(list);
    }

    [RelayCommand] private void Add() { EditCustomer = new CustomerDto { Type = 0 }; IsEditing = true; }

    [RelayCommand]
    private void Edit()
    {
        if (SelectedCustomer == null) return;
        EditCustomer = new CustomerDto { Id = SelectedCustomer.Id, Type = 0, Code = SelectedCustomer.Code, Name = SelectedCustomer.Name, TaxNo = SelectedCustomer.TaxNo, Contact = SelectedCustomer.Contact, Phone = SelectedCustomer.Phone, Address = SelectedCustomer.Address, BankName = SelectedCustomer.BankName, BankAccount = SelectedCustomer.BankAccount };
        IsEditing = true;
    }

    [RelayCommand]
    private async Task Save()
    {
        if (EditCustomer.Id == 0) await _api.PostAsync<CustomerDto>("api/customers", EditCustomer);
        else await _api.PutAsync($"api/customers/{EditCustomer.Id}", EditCustomer);
        IsEditing = false; await Load();
    }

    [RelayCommand] private void Cancel() => IsEditing = false;

    [RelayCommand]
    private async Task Delete()
    {
        if (SelectedCustomer == null) return;
        var result = System.Windows.MessageBox.Show($"确定要删除客户「{SelectedCustomer.Name}」吗？", "确认删除", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
        if (result != System.Windows.MessageBoxResult.Yes) return;
        try { await _api.DeleteAsync($"api/customers/{SelectedCustomer.Id}"); await Load(); }
        catch (Exception ex) { System.Windows.MessageBox.Show($"删除失败: {ex.Message}", "错误", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning); }
    }
}

public class CustomerDto
{
    public int Id { get; set; }
    public int Type { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string TaxNo { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string BankName { get; set; } = "";
    public string BankAccount { get; set; } = "";
    public override bool Equals(object? obj) => obj is CustomerDto o && o.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}
