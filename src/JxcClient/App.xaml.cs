using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using JxcClient.Services;
using JxcClient.ViewModels;

namespace JxcClient;

public partial class App : Application
{
    private static Mutex? _mutex;

    public static ServiceProvider Services { get; private set; } = null!;
    private Process? _apiProcess;

    public App()
    {
        _mutex = new Mutex(true, "JxcSystem_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            _mutex = null;
            var result = MessageBox.Show(
                "程序已在运行中（可能卡在后台）。\n\n点击「是」强制关闭旧进程并重新启动。\n点击「否」退出。",
                "进销存管理系统", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                // Kill old processes and let this instance take over
                foreach (var p in Process.GetProcessesByName("进销存管理系统"))
                    try { p.Kill(); p.WaitForExit(3000); } catch { }
                foreach (var p in Process.GetProcessesByName("JxcApi"))
                    try { p.Kill(); p.WaitForExit(3000); } catch { }
                Thread.Sleep(800);
                // Retry mutex
                _mutex = new Mutex(true, "JxcSystem_SingleInstance", out createdNew);
                if (!createdNew)
                {
                    MessageBox.Show("无法获取单实例锁，请手动结束进程后重试。", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    Environment.Exit(0);
                    return;
                }
            }
            else
            {
                Environment.Exit(0);
                return;
            }
        }

        try
        {
            Log.Info("应用程序启动");

            var sc = new ServiceCollection();
            sc.AddSingleton<ApiClient>();
            sc.AddSingleton<LoginViewModel>();
            sc.AddSingleton<MainViewModel>();
            sc.AddSingleton<ProductsViewModel>();
            sc.AddSingleton<CustomersViewModel>();
            sc.AddSingleton<SuppliersViewModel>();
            sc.AddSingleton<ContractTemplatesViewModel>();
            sc.AddSingleton<ContractsViewModel>();
            sc.AddSingleton<PurchaseOrdersViewModel>();
            sc.AddSingleton<SalesOrdersViewModel>();
            sc.AddSingleton<InventoryViewModel>();
            sc.AddSingleton<StockChecksViewModel>();
            sc.AddSingleton<ReportsViewModel>();
            sc.AddSingleton<AuditLogsViewModel>();
            sc.AddSingleton<CategoriesViewModel>();
            sc.AddSingleton<HomeViewModel>();
            sc.AddSingleton<UsersViewModel>();
            Services = sc.BuildServiceProvider();

            Log.Info("服务注册完成");
        }
        catch (Exception ex)
        {
            Log.Error("App 构造函数异常", ex);
            var msg = ex.ToString();
            File.WriteAllText("crash.log", msg);
            MessageBox.Show("启动失败:\n" + ex.Message, "致命错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        if (_mutex == null) { Shutdown(); return; }
        // UI 线程未处理异常
        DispatcherUnhandledException += (s, ex) =>
        {
            Log.Error("UI 未处理异常", ex.Exception);
            ex.Handled = true;
        };

        // AppDomain 未处理异常
        AppDomain.CurrentDomain.UnhandledException += (s, ex) =>
        {
            var exObj = ex.ExceptionObject as Exception;
            var crashLog = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
            System.IO.File.AppendAllText(crashLog,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] AppDomain Crash\n{exObj}\n---\n");
            Log.Error("AppDomain 未处理异常", exObj ?? new Exception(ex.ExceptionObject.ToString()));
        };

        // Task 未观察异常
        TaskScheduler.UnobservedTaskException += (s, ex) =>
        {
            var crashLog = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
            System.IO.File.AppendAllText(crashLog,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Task Crash\n{ex.Exception}\n---\n");
            Log.Error("Task 未观察异常", ex.Exception);
            ex.SetObserved();
        };

        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        Log.Info("启动 API...");
        if (!StartApi())
        {
            Log.Error("API 启动失败，程序退出");
            Shutdown();
            return;
        }
        Log.Info("API 启动成功");

        try
        {
            var loginVm = Services.GetRequiredService<LoginViewModel>();
            var loginWindow = new LoginWindow { DataContext = loginVm };
            loginVm.LoginSucceeded += () => { loginWindow.DialogResult = true; };
            Log.Info("显示登录窗口");
            if (loginWindow.ShowDialog() != true)
            {
                Shutdown();
                return;
            }

            Log.Info("登录成功，进入主窗口");
            var mainVm = Services.GetRequiredService<MainViewModel>();
            var mainWindow = new MainWindow { DataContext = mainVm };
            mainWindow.ShowDialog();
        }
        catch (Exception ex)
        {
            Log.Error("登录窗口异常", ex);
            MessageBox.Show("启动失败:\n" + ex.ToString(), "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool StartApi()
    {
        // Kill any leftover API processes from previous sessions
        try
        {
            foreach (var p in Process.GetProcessesByName("JxcApi"))
            {
                try { p.Kill(); p.WaitForExit(3000); } catch { }
            }
            Thread.Sleep(500);
        }
        catch { }

        // Look for API exe in same directory as client
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var apiExe = Path.Combine(baseDir, "JxcApi.exe");

        if (!File.Exists(apiExe))
        {
            var msg = "API 程序未找到:\n" + baseDir;
            Log.Error(msg);
            MessageBox.Show(msg, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }

        Log.Info("启动 API 进程: " + apiExe);

        _apiProcess = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = apiExe,
                WorkingDirectory = baseDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            }
        };
        _apiProcess.Start();

        // 给 EnsureCreated 建表时间（首次启动需 4-5 秒）
        Thread.Sleep(3000);

        // Wait for API to be ready (up to 30 seconds)
        for (int i = 0; i < 60; i++)
        {
            try
            {
                using var c = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
                var r = c.GetAsync("http://localhost:5090/api/health").Result;
                if (r.IsSuccessStatusCode) return true;
            }
            catch { Thread.Sleep(500); }
        }

        // If we get here, API didn't start
        var errorMsg = "API 启动失败.\n目录: " + baseDir;
        try
        {
            if (_apiProcess.HasExited)
            {
                errorMsg += "\n退出码: " + _apiProcess.ExitCode;
                Log.Error($"API 进程已退出，退出码: {_apiProcess.ExitCode}");
            }
        }
        catch { }
        Log.Error(errorMsg);
        MessageBox.Show(errorMsg, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        return false;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            if (_apiProcess != null && !_apiProcess.HasExited)
            {
                Log.Info("关闭 API 进程");
                _apiProcess.Kill();
                _apiProcess.Dispose();
            }
        }
        catch (Exception ex)
        {
            Log.Error("关闭 API 进程失败", ex);
        }
        Log.Info("应用程序退出");
        base.OnExit(e);
    }
}
