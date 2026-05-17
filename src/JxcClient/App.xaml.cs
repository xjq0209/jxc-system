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
            MessageBox.Show("Error:\n" + ex.ToString(), "Fatal", MessageBoxButton.OK, MessageBoxImage.Error);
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

        if (!StartApi())
        {
            Shutdown();
            return;
        }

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
            MessageBox.Show("Error: " + ex.ToString(), "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool StartApi()
    {
        // First check if API is already running
        try
        {
            using var c = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var r = c.GetAsync("http://localhost:5090/swagger/index.html").Result;
            if (r.IsSuccessStatusCode) return true; // Already running
        }
        catch { /* Not running, need to start */ }

        // Navigate from client bin to API bin:
        // bin/Debug/net8.0-windows -> 4 levels up -> src -> JxcApi/bin/Debug/net8.0
        var clientDir = AppDomain.CurrentDomain.BaseDirectory;
        var apiDir = Path.GetFullPath(Path.Combine(clientDir,
            "..", "..", "..", "..", "JxcApi", "bin", "Debug", "net8.0"));
        var apiExe = Path.Combine(apiDir, "JxcApi.exe");

        if (!File.Exists(apiExe))
        {
            MessageBox.Show("API not found:\n" + apiExe, "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }

        _apiProcess = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = apiExe,
                WorkingDirectory = apiDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            }
        };
        _apiProcess.Start();

        // Wait for API to be ready (up to 30 seconds)
        for (int i = 0; i < 60; i++)
        {
            try
            {
                using var c = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
                var r = c.GetAsync("http://localhost:5090/swagger/index.html").Result;
                if (r.IsSuccessStatusCode) return true;
            }
            catch { Thread.Sleep(500); }
        }

        // If we get here, API didn't start
        var errorMsg = "API failed to start.\nPath: " + apiExe + "\nWorkingDir: " + apiDir;
        try
        {
            if (_apiProcess.HasExited)
                errorMsg += "\nExitCode: " + _apiProcess.ExitCode;
        }
        catch { }
        MessageBox.Show(errorMsg, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        return false;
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
