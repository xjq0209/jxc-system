using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using JxcClient.Services;
using JxcClient.ViewModels;

namespace JxcClient;

public partial class App : Application
{
    public static ServiceProvider Services { get; private set; } = null!;

    public App()
    {
        try
        {
            var sc = new ServiceCollection();
            sc.AddSingleton<ApiClient>();
            sc.AddSingleton<LoginViewModel>();
            sc.AddSingleton<MainViewModel>();
            sc.AddSingleton<ProductsViewModel>();
            sc.AddSingleton<CustomersViewModel>();
            sc.AddSingleton<ContractTemplatesViewModel>();
            sc.AddSingleton<ContractsViewModel>();
            sc.AddSingleton<PurchaseOrdersViewModel>();
            sc.AddSingleton<SalesOrdersViewModel>();
            sc.AddSingleton<InventoryViewModel>();
            sc.AddSingleton<StockChecksViewModel>();
            sc.AddSingleton<ReportsViewModel>();
            sc.AddSingleton<AuditLogsViewModel>();
            Services = sc.BuildServiceProvider();
        }
        catch (Exception ex)
        {
            System.IO.File.WriteAllText("client-crash.log", ex.ToString());
            MessageBox.Show("App Init Error:\n" + ex.ToString(), "Fatal", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (s, ex) =>
        {
            MessageBox.Show("Unhandled: " + ex.Exception.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };

        try
        {
            var loginVm = Services.GetRequiredService<LoginViewModel>();
            var loginWindow = new LoginWindow { DataContext = loginVm };

            loginVm.LoginSucceeded += () =>
            {
                var mainVm = Services.GetRequiredService<MainViewModel>();
                var mainWindow = new MainWindow { DataContext = mainVm };
                mainWindow.Show();
                loginWindow.Close();
            };

            loginWindow.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Startup Error: " + ex.ToString(), "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
