using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;
using JxcClient.Views;
using Microsoft.Extensions.DependencyInjection;

namespace JxcClient.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private object? _currentPage;
    [ObservableProperty] private string _pageTitle = "首页";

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
        ApplyRolePermissions(api.CurrentRole ?? "管理员");
    }

    private void ApplyRolePermissions(string role)
    {
        Role = role;
        if (role == "管理员") return;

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
            case "采购员":
                CanManagePurchase = true;
                CanManageCustomers = true;
                CanManageProducts = true;
                break;
            case "销售员":
                CanManageSales = true;
                CanManageCustomers = true;
                CanManageProducts = true;
                break;
            case "仓管员":
                CanManageInventory = true;
                CanManageProducts = true;
                break;
            case "财务":
                CanViewReports = true;
                CanManageContracts = true;
                break;
        }
    }

    [RelayCommand]
    private void NavigateHome() { CurrentPage = null; PageTitle = "首页"; }

    [RelayCommand]
    private void NavigateProducts()
    {
        var vm = App.Services.GetRequiredService<ProductsViewModel>();
        vm.LoadCommand.Execute(null);
        CurrentPage = new ProductsPage { DataContext = vm };
        PageTitle = "商品管理";
    }

    [RelayCommand]
    private void NavigateCustomers()
    {
        var vm = App.Services.GetRequiredService<CustomersViewModel>();
        vm.LoadCommand.Execute(null);
        CurrentPage = new CustomersPage { DataContext = vm };
        PageTitle = "客户/供应商";
    }

    [RelayCommand]
    private void NavigateContracts()
    {
        var vm = App.Services.GetRequiredService<ContractsViewModel>();
        vm.LoadCommand.Execute(null);
        CurrentPage = new ContractsPage { DataContext = vm };
        PageTitle = "合同管理";
    }

    [RelayCommand]
    private void NavigatePurchase()
    {
        var vm = App.Services.GetRequiredService<PurchaseOrdersViewModel>();
        vm.LoadCommand.Execute(null);
        CurrentPage = new PurchaseOrdersPage { DataContext = vm };
        PageTitle = "进货管理";
    }

    [RelayCommand]
    private void NavigateSales()
    {
        var vm = App.Services.GetRequiredService<SalesOrdersViewModel>();
        vm.LoadCommand.Execute(null);
        CurrentPage = new SalesOrdersPage { DataContext = vm };
        PageTitle = "销售管理";
    }

    [RelayCommand]
    private void NavigateInventory()
    {
        var vm = App.Services.GetRequiredService<InventoryViewModel>();
        vm.LoadCommand.Execute(null);
        CurrentPage = new InventoryPage { DataContext = vm };
        PageTitle = "库存管理";
    }

    [RelayCommand]
    private void NavigateReports()
    {
        var vm = App.Services.GetRequiredService<ReportsViewModel>();
        CurrentPage = new ReportsPage { DataContext = vm };
        PageTitle = "财务报表";
    }
}
