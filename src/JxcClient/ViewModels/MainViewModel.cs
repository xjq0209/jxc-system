using System.Windows;
using System.Windows.Controls;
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
        ApplyRolePermissions(ApiClient.CurrentRole ?? "管理员");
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

    private void SafeNavigate(string pageName, Func<UserControl> createPage)
    {
        try
        {
            CurrentPage = createPage();
            PageTitle = pageName;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Navigation Error ({pageName}):\n{ex.Message}\n\n{ex.StackTrace}",
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private void NavigateHome() { CurrentPage = null; PageTitle = "首页"; }

    [RelayCommand]
    private void NavigateProducts() => SafeNavigate("商品管理", () =>
    {
        var vm = App.Services.GetRequiredService<ProductsViewModel>();
        vm.LoadCommand.Execute(null);
        return new ProductsPage { DataContext = vm };
    });

    [RelayCommand]
    private void NavigateCustomers() => SafeNavigate("客户/供应商", () =>
    {
        var vm = App.Services.GetRequiredService<CustomersViewModel>();
        vm.LoadCommand.Execute(null);
        return new CustomersPage { DataContext = vm };
    });

    [RelayCommand]
    private void NavigateContracts() => SafeNavigate("合同管理", () =>
    {
        var vm = App.Services.GetRequiredService<ContractsViewModel>();
        vm.LoadCommand.Execute(null);
        return new ContractsPage { DataContext = vm };
    });

    [RelayCommand]
    private void NavigatePurchase() => SafeNavigate("进货管理", () =>
    {
        var vm = App.Services.GetRequiredService<PurchaseOrdersViewModel>();
        vm.LoadCommand.Execute(null);
        return new PurchaseOrdersPage { DataContext = vm };
    });

    [RelayCommand]
    private void NavigateSales() => SafeNavigate("销售管理", () =>
    {
        var vm = App.Services.GetRequiredService<SalesOrdersViewModel>();
        vm.LoadCommand.Execute(null);
        return new SalesOrdersPage { DataContext = vm };
    });

    [RelayCommand]
    private void NavigateInventory() => SafeNavigate("库存管理", () =>
    {
        var vm = App.Services.GetRequiredService<InventoryViewModel>();
        vm.LoadCommand.Execute(null);
        return new InventoryPage { DataContext = vm };
    });

    [RelayCommand]
    private void NavigateReports() => SafeNavigate("财务报表", () =>
    {
        var vm = App.Services.GetRequiredService<ReportsViewModel>();
        return new ReportsPage { DataContext = vm };
    });

    [RelayCommand]
    private void NavigateTemplates() => SafeNavigate("模板识别", () =>
    {
        var vm = App.Services.GetRequiredService<TemplateParserViewModel>();
        return new TemplateParserPage { DataContext = vm };
    });
}
