using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Text;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;
using JxcClient.Views;
using Microsoft.Extensions.DependencyInjection;

// ReSharper disable once RedundantUsingDirective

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
    [ObservableProperty] private bool _canManageCategories = true;
    [ObservableProperty] private bool _canManageUsers = true;
    [ObservableProperty] private bool _canManageSuppliers = true;

    public MainViewModel(ApiClient api)
    {
        _api = api;
        ApplyRolePermissions(ApiClient.CurrentRole ?? "管理员");
        // 首页默认显示 HomePage
        NavigateHome();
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
        CanManageCategories = false;
        CanManageUsers = false;

        switch (role)
        {
            case "采购员":
                CanManagePurchase = true;
                CanManageCustomers = true;
                CanManageSuppliers = true;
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
    private void NavigateHome()
    {
        var vm = App.Services.GetRequiredService<HomeViewModel>();
        CurrentPage = new HomePage { DataContext = vm };
        PageTitle = "首页";
    }

    [RelayCommand]
    private void NavigateCategories() => SafeNavigate("商品分类", () =>
    {
        var vm = App.Services.GetRequiredService<CategoriesViewModel>();
        vm.LoadCommand.Execute(null);
        return new CategoriesPage { DataContext = vm };
    });

    [RelayCommand]
    private void NavigateProducts() => SafeNavigate("商品管理", () =>
    {
        var vm = App.Services.GetRequiredService<ProductsViewModel>();
        vm.LoadCommand.Execute(null);
        return new ProductsPage { DataContext = vm };
    });

    [RelayCommand]
    private void NavigateCustomers() => SafeNavigate("客户管理", () =>
    {
        var vm = App.Services.GetRequiredService<CustomersViewModel>();
        vm.LoadCommand.Execute(null);
        return new CustomersPage { DataContext = vm };
    });

    [RelayCommand]
    private void NavigateSuppliers() => SafeNavigate("供应商管理", () =>
    {
        var vm = App.Services.GetRequiredService<SuppliersViewModel>();
        vm.LoadCommand.Execute(null);
        return new SuppliersPage { DataContext = vm };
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
    private void NavigateAuditLogs() => SafeNavigate("审计日志", () =>
    {
        var vm = App.Services.GetRequiredService<AuditLogsViewModel>();
        vm.LoadCommand.Execute(null);
        return new AuditLogsPage { DataContext = vm };
    });

    [RelayCommand]
    private void NavigateUsers()
    {
        // Password gate
        var dialog = new Window
        {
            Title = "安全验证", Width = 360, Height = 200,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize
        };
        var sp = new StackPanel { Margin = new Thickness(20) };
        sp.Children.Add(new TextBlock { Text = "进入用户管理需要管理员密码：", Margin = new Thickness(0, 0, 0, 8), FontSize = 14 });
        var pwdBox = new PasswordBox { Height = 30, FontSize = 16 };
        sp.Children.Add(pwdBox);
        var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var okBtn = new Button { Content = "确定", Width = 70, Height = 30, IsDefault = true };
        var cancelBtn = new Button { Content = "取消", Width = 70, Height = 30, Margin = new Thickness(8, 0, 0, 0), IsCancel = true };
        btnPanel.Children.Add(okBtn);
        btnPanel.Children.Add(cancelBtn);
        sp.Children.Add(btnPanel);
        dialog.Content = sp;

        bool ok = false;
        okBtn.Click += (_, _) => { ok = true; dialog.Close(); };
        cancelBtn.Click += (_, _) => dialog.Close();
        pwdBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { ok = true; dialog.Close(); } };
        dialog.ShowDialog();

        if (!ok || string.IsNullOrEmpty(pwdBox.Password))
            return;

        // Verify password synchronously
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri("http://localhost:5090") };
            var loginData = System.Text.Json.JsonSerializer.Serialize(new { username = "admin", password = pwdBox.Password });
            var resp = http.PostAsync("/api/auth/login", new StringContent(loginData, Encoding.UTF8, "application/json")).Result;
            if (!resp.IsSuccessStatusCode)
            {
                MessageBox.Show("密码错误！", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        catch
        {
            MessageBox.Show("验证失败，无法连接服务器。", "错误", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        SafeNavigate("用户管理", () =>
        {
            var vm = App.Services.GetRequiredService<UsersViewModel>();
            vm.LoadCommand.Execute(null);
            return new UsersPage { DataContext = vm };
        });
    }
}
