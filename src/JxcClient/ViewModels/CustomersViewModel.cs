using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class CustomersViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private ObservableCollection<CustomerDto> _customers = new();
    [ObservableProperty] private CustomerDto? _selectedCustomer;
    [ObservableProperty] private CustomerDto _editCustomer = new();
    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private string _searchKeyword = "";
    [ObservableProperty] private int? _filterType;

    public int FilterTypeIndex
    {
        get => FilterType switch { null => 0, 0 => 1, 1 => 2, _ => 0 };
        set => FilterType = value switch { 0 => null, 1 => 0, 2 => 1, _ => null };
    }

    public CustomersViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    public async Task Load()
    {
        var list = await _api.GetListAsync<CustomerDto>("api/customers");
        Customers = new ObservableCollection<CustomerDto>(list);
    }

    [RelayCommand]
    private async Task Search()
    {
        var url = $"api/customers?keyword={Uri.EscapeDataString(SearchKeyword)}";
        if (FilterType.HasValue)
            url += $"&type={FilterType.Value}";
        var list = await _api.GetListAsync<CustomerDto>(url);
        Customers = new ObservableCollection<CustomerDto>(list);
    }

    [RelayCommand]
    private void Add()
    {
        EditCustomer = new CustomerDto();
        IsEditing = true;
    }

    [RelayCommand]
    private void Edit()
    {
        if (SelectedCustomer == null) return;
        EditCustomer = new CustomerDto
        {
            Id = SelectedCustomer.Id, Type = SelectedCustomer.Type,
            Code = SelectedCustomer.Code, Name = SelectedCustomer.Name,
            TaxNo = SelectedCustomer.TaxNo, Contact = SelectedCustomer.Contact,
            Phone = SelectedCustomer.Phone, Address = SelectedCustomer.Address,
            BankName = SelectedCustomer.BankName, BankAccount = SelectedCustomer.BankAccount
        };
        IsEditing = true;
    }

    [RelayCommand]
    private async Task Save()
    {
        if (EditCustomer.Id == 0)
            await _api.PostAsync<CustomerDto>("api/customers", EditCustomer);
        else
            await _api.PutAsync($"api/customers/{EditCustomer.Id}", EditCustomer);
        IsEditing = false;
        await Load();
    }

    [RelayCommand]
    private void Cancel() => IsEditing = false;

    [RelayCommand]
    private async Task Delete()
    {
        if (SelectedCustomer == null) return;
        await _api.DeleteAsync($"api/customers/{SelectedCustomer.Id}");
        await Load();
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
}
