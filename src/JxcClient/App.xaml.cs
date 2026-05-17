using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using JxcClient.Services;
using JxcClient.ViewModels;

namespace JxcClient;

public partial class App : Application
{
    public static ServiceProvider Services { get; private set; } = null!;
    private Process? _apiProcess;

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
            File.WriteAllText("crash.log", ex.ToString());
            MessageBox.Show("Init Error:\n" + ex.ToString(), "Fatal", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (s, ex) =>
        {
            MessageBox.Show("Error: " + ex.Exception.Message, "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };

        // Start API silently
        StartApi();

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
            MessageBox.Show("Startup Error: " + ex.ToString(), "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void StartApi()
    {
        var apiDir = Path.GetFullPath(
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "src", "JxcApi", "bin", "Debug", "net8.0"));
        var apiPath = Path.Combine(apiDir, "JxcApi.exe");

        if (!File.Exists(apiPath))
        {
            // Fallback: try same directory as client
            apiDir = AppDomain.CurrentDomain.BaseDirectory;
            apiPath = Path.Combine(apiDir, "JxcApi.exe");
        }

        if (!File.Exists(apiPath))
        {
            MessageBox.Show("API not found: " + apiPath, "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        _apiProcess = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = apiPath,
                WorkingDirectory = apiDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            }
        };

        _apiProcess.Start();

        // Wait for API to be ready
        var ready = false;
        for (int i = 0; i < 30; i++)
        {
            try
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
                var response = client.GetAsync("http://localhost:5090/swagger/index.html").Result;
                if (response.IsSuccessStatusCode) { ready = true; break; }
            }
            catch { Thread.Sleep(500); }
        }

        if (!ready)
            MessageBox.Show("API service failed to start.", "Warning",
                MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            if (_apiProcess != null && !_apiProcess.HasExited)
            {
                _apiProcess.Kill();
                _apiProcess.Dispose();
            }
        }
        catch { }
        base.OnExit(e);
    }
}
