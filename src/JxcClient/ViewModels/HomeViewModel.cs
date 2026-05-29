using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;
using Microsoft.Win32;

namespace JxcClient.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private string _version = "1.5";
    [ObservableProperty] private string _lastUpdated = "2026-05-22";

    // 统计卡片
    [ObservableProperty] private int _productCount;
    [ObservableProperty] private int _customerCount;
    [ObservableProperty] private int _orderCount;
    [ObservableProperty] private decimal _inventoryCount;
    [ObservableProperty] private int _userCount;
    [ObservableProperty] private bool _statsLoaded;

    public HomeViewModel(ApiClient api)
    {
        _api = api;
        _ = LoadStats();
    }

    private async Task LoadStats()
    {
        try
        {
            var stats = await _api.GetAsync<SystemStatsDto>("api/system/stats");
            if (stats != null)
            {
                ProductCount = stats.productCount;
                CustomerCount = stats.customerCount;
                OrderCount = stats.orderCount;
                InventoryCount = stats.inventoryCount;
                UserCount = stats.userCount;
                StatsLoaded = true;
            }
        }
        catch { /* 统计加载失败不影响首页显示 */ }
    }

    public System.Collections.ObjectModel.ObservableCollection<UpdateLogEntry> UpdateLog { get; } = new()
    {
        new UpdateLogEntry("1.5", "2026-05-22", "正式发布版本：合同 PDF 模板系统重构，支持 {{placeholder}} 占位符；权限中间件路径匹配加固；分页优化；报表 SQLite 兼容修复；int.Parse 改为 TryParse；Health 端点授权修复；删除保护恢复；双击编辑；防连击；编码修复；5 轮全量 QA 验收通过"),
        new UpdateLogEntry("1.10", "2026-05-19", "QuestPDF 降级至 2024.12.0 修复布局冲突；合同 PDF 生成恢复 Logo/表格边框/公章图片；修复移除 EPPlus 后的引用残留"),
        new UpdateLogEntry("1.09", "2026-05-18", "EPPlus → ClosedXML 替换，免除商业授权费用；安装包 setup.bat；用户手册；关于对话框；激活码防盗用机制"),
        new UpdateLogEntry("1.08", "2026-05-18", "移除无用的模板识别模块（Controller/ViewModel/页面/OpenXml 依赖）"),
        new UpdateLogEntry("1.07", "2026-05-18", "修复 JWT 密钥签发与校验不一致导致所有接口 401；更新日志改为倒序展示"),
        new UpdateLogEntry("1.06", "2026-05-18", "JWT 密钥首次运行自动随机生成；添加数据库备份功能；补充用户管理 WPF 页面；EPPlus 许可证可配置"),
        new UpdateLogEntry("1.05", "2026-05-18", "添加日志文件输出：API 请求日志 logs/api-*.log，客户端运行日志 logs/client-*.log"),
        new UpdateLogEntry("1.04", "2026-05-18", "发布准备：移除 Npgsql/Swagger/EFDesign 无用依赖减小体积 70%；添加审计日志导航；创建一键发布脚本 publish.bat"),
        new UpdateLogEntry("1.03", "2026-05-18", "修复盘点页面查看详情/保存/完成接口不匹配、采购/销售编辑不传Id、合同/模板搜索失效、库存流水按商品名过滤失效"),
        new UpdateLogEntry("1.02", "2026-05-18", "修复商品分类父/子导航属性自引用导致的 JSON 循环引用崩溃"),
        new UpdateLogEntry("1.01", "2026-05-18", "新增商品分类管理页面；修复盘点循环引用和库存调拨 NOT NULL 错误"),
        new UpdateLogEntry("1.00", "2026-05-17", "初始版本：基础资料、采购、销售、库存、合同、报表全模块上线"),
    };

    [RelayCommand]
    private async Task BackupDatabase()
    {
        try
        {
            var dlg = new SaveFileDialog
            {
                FileName = $"jxcsystem_backup_{DateTime.Now:yyyyMMdd_HHmmss}.db",
                DefaultExt = ".db",
                Filter = "数据库文件 (*.db)|*.db|所有文件 (*.*)|*.*"
            };
            if (dlg.ShowDialog() != true) return;

            var data = await _api.GetByteArrayAsync("api/system/backup");
            await System.IO.File.WriteAllBytesAsync(dlg.FileName, data);
            System.Windows.MessageBox.Show($"备份成功！\n已保存至: {dlg.FileName}", "备份完成",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"备份失败: {ex.Message}", "错误",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
    }
}

public class SystemStatsDto
{
    public int productCount { get; set; }
    public int customerCount { get; set; }
    public int orderCount { get; set; }
    public decimal inventoryCount { get; set; }
    public int userCount { get; set; }
}

public record UpdateLogEntry(string Version, string Date, string Description);
