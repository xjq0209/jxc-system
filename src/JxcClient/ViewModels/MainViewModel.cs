using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private object? _currentPage;
    [ObservableProperty] private string _pageTitle = "首页";

    // Role-based menu visibility
    [ObservableProperty] private string _role = "";
    [ObservableProperty] private bool _canManageProducts = true;
    [ObservableProperty] private bool _canManageCustomers = true;
    [ObservableProperty] private bool _canManageContracts = true;
    [ObservableProperty] private bool _canManagePurchase = true;
    [ObservableProperty] private bool _canManageSales = true;
    [ObservableProperty] private bool _canManageInventory = true;
    [ObservableProperty] private bool _canViewReports = true;
    [ObservableProperty] private bool _canManageUsers = true;

    public MainViewModel(ApiClient api)
    {
        _api = api;
        ApplyRolePermissions(api.CurrentRole ?? "Admin");
    }

    private void ApplyRolePermissions(string role)
    {
        Role = role;
        if (role == "Admin") return;

        CanManageProducts = false;
        CanManageCustomers = false;
        CanManageContracts = false;
        CanManagePurchase = false;
        CanManageSales = false;
        CanManageInventory = false;
        CanViewReports = false;
        CanManageUsers = false;

        switch (role)
        {
            case "Purchaser":
                CanManagePurchase = true;
                CanManageCustomers = true;
                CanManageProducts = true;
                break;
            case "Salesperson":
                CanManageSales = true;
                CanManageCustomers = true;
                CanManageProducts = true;
                break;
            case "WarehouseKeeper":
                CanManageInventory = true;
                CanManageProducts = true;
                break;
            case "Finance":
                CanViewReports = true;
                CanManageContracts = true;
                break;
        }
    }

    [RelayCommand] private void NavigateHome() { CurrentPage = null; PageTitle = "首页"; }
    [RelayCommand] private void NavigateProducts() { PageTitle = "商品管理"; }
    [RelayCommand] private void NavigateCustomers() { PageTitle = "客户/供应商"; }
    [RelayCommand] private void NavigateContracts() { PageTitle = "合同管理"; }
    [RelayCommand] private void NavigatePurchase() { PageTitle = "进货管理"; }
    [RelayCommand] private void NavigateSales() { PageTitle = "销售管理"; }
    [RelayCommand] private void NavigateInventory() { PageTitle = "库存管理"; }
    [RelayCommand] private void NavigateReports() { PageTitle = "财务报表"; }
}
