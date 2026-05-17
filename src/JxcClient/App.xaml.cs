using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using JxcClient.Services;
using JxcClient.ViewModels;

namespace JxcClient;

public partial class App : Application
{
    private readonly ServiceProvider _services;

    public App()
    {
        var sc = new ServiceCollection();
        sc.AddHttpClient<ApiClient>(c =>
            c.BaseAddress = new Uri("http://localhost:5090"));
        sc.AddSingleton<LoginViewModel>();
        sc.AddSingleton<MainViewModel>();
        sc.AddSingleton<ContractTemplatesViewModel>();
        sc.AddSingleton<ContractsViewModel>();
        sc.AddSingleton<PurchaseOrdersViewModel>();
        sc.AddSingleton<SalesOrdersViewModel>();
        sc.AddSingleton<InventoryViewModel>();
        sc.AddSingleton<StockChecksViewModel>();
        sc.AddSingleton<ReportsViewModel>();
        sc.AddSingleton<AuditLogsViewModel>();
        _services = sc.BuildServiceProvider();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        var loginVm = _services.GetRequiredService<LoginViewModel>();
        var loginWindow = new LoginWindow { DataContext = loginVm };

        loginVm.LoginSucceeded += () =>
        {
            var mainVm = _services.GetRequiredService<MainViewModel>();
            var mainWindow = new MainWindow { DataContext = mainVm };
            mainWindow.Show();
            loginWindow.Close();
        };

        loginWindow.ShowDialog();
    }
}
