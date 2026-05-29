using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;
using Microsoft.Win32;

namespace JxcClient.ViewModels;

public partial class ReportsViewModel : ObservableObject
{
    private readonly ApiClient _api;

    // Report type selection
    public ObservableCollection<ReportTypeItem> ReportTypes { get; } = new();
    [ObservableProperty] private ReportTypeItem? _selectedReportType;

    // Date filters
    [ObservableProperty] private DateTime? _startDate = DateTime.Now.AddMonths(-1);
    [ObservableProperty] private DateTime? _endDate = DateTime.Now;

    // Year/Month (for inventory-monthly)
    public static List<string> YearList { get; } = CreateYearList();
    public static List<string> MonthList { get; } = new(new[] { "全部" }.Concat(Enumerable.Range(1, 12).Select(m => m + "月")));
    [ObservableProperty] private string _selectedYear = DateTime.Now.Year.ToString();
    [ObservableProperty] private string _selectedMonth = "全部";

    private static List<string> CreateYearList()
    {
        var list = new List<string> { "全部" };
        for (int y = 2020; y <= 2030; y++) list.Add(y.ToString());
        return list;
    }

    // Dropdown filter data
    [ObservableProperty] private ObservableCollection<SupplierLiteDto> _suppliers = new();
    [ObservableProperty] private ObservableCollection<CustomerLiteDto> _customers = new();
    [ObservableProperty] private ObservableCollection<WarehouseLiteDto> _warehouses = new();
    [ObservableProperty] private SupplierLiteDto? _selectedSupplier;
    [ObservableProperty] private CustomerLiteDto? _selectedCustomer;
    [ObservableProperty] private WarehouseLiteDto? _selectedWarehouse;

    // Computed
    public bool IsInventoryReport => SelectedReportType?.ExportType == "inventory";

    // Results
    [ObservableProperty] private DataTable? _resultsTable;
    [ObservableProperty] private string _resultTitle = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _isLoading;

    public DataView? ResultsView => ResultsTable?.DefaultView;

    // Column name translations
    private static readonly Dictionary<string, string> ColumnNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["supplierName"] = "供应商",
        ["customerName"] = "客户",
        ["productName"] = "商品名称",
        ["productCode"] = "商品编码",
        ["spec"] = "规格",
        ["unit"] = "单位",
        ["purchasePrice"] = "采购单价",
        ["totalQuantity"] = "总数量",
        ["totalAmount"] = "总金额",
        ["totalSales"] = "销售总额",
        ["totalPurchases"] = "采购总额",
        ["totalRevenue"] = "总收入",
        ["totalCost"] = "总成本",
        ["grossProfit"] = "毛利",
        ["grossMargin"] = "毛利率(%)",
        ["profit"] = "利润",
        ["balance"] = "余额",
        ["orderCount"] = "订单数",
        ["beginQuantity"] = "期初数量",
        ["inQuantity"] = "入库数量",
        ["outQuantity"] = "出库数量",
        ["endQuantity"] = "期末数量",
        ["customerId"] = "客户ID",
        ["supplierId"] = "供应商ID",
    };

    public ReportsViewModel(ApiClient api)
    {
        _api = api;

        ReportTypes.Add(new ReportTypeItem("purchase", "purchase-summary", "进货汇总"));
        ReportTypes.Add(new ReportTypeItem("sales", "sales-summary", "销售汇总"));
        ReportTypes.Add(new ReportTypeItem("profit", "sales-profit", "销售利润分析"));
        ReportTypes.Add(new ReportTypeItem("inventory", "inventory-monthly", "库存月度报表"));
        ReportTypes.Add(new ReportTypeItem("receivables", "receivables", "应收帐款"));
        ReportTypes.Add(new ReportTypeItem("payables", "payables", "应付帐款"));

        SelectedReportType = ReportTypes[0];
    }

    partial void OnSelectedReportTypeChanged(ReportTypeItem? value)
    {
        OnPropertyChanged(nameof(IsInventoryReport));
    }

    partial void OnResultsTableChanged(DataTable? value)
    {
        OnPropertyChanged(nameof(ResultsView));
    }

    private async Task LoadFiltersAsync()
    {
        try
        {
            var suppliers = await _api.GetPaginatedListAsync<SupplierLiteDto>("api/customers?type=1&pageSize=200");
            Suppliers = new ObservableCollection<SupplierLiteDto>(suppliers);

            var customers = await _api.GetPaginatedListAsync<CustomerLiteDto>("api/customers?type=0&pageSize=200");
            Customers = new ObservableCollection<CustomerLiteDto>(customers);

            var warehouses = await _api.GetListAsync<WarehouseLiteDto>("api/warehouses");
            Warehouses = new ObservableCollection<WarehouseLiteDto>(warehouses);
        }
        catch { /* filter data is optional */ }
    }

    [RelayCommand]
    public async Task Load()
    {
        if (SelectedReportType == null)
        {
            StatusMessage = "请选择报表类型";
            return;
        }

        IsLoading = true;
        StatusMessage = "";
        ResultTitle = SelectedReportType.DisplayName;

        try
        {
            await LoadFiltersAsync();

            var url = BuildReportUrl(false);
            var json = await _api.GetStringAsync(url);
            ResultsTable = JsonToDataTable(json);
            StatusMessage = ResultsTable.Rows.Count > 0
                ? $"共 {ResultsTable.Rows.Count} 条记录"
                : "无数据";
        }
        catch (Exception ex)
        {
            StatusMessage = $"加载失败: {ex.Message}";
            ResultsTable = null;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    public async Task Export()
    {
        if (SelectedReportType == null)
        {
            StatusMessage = "请选择报表类型";
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "Excel (*.xlsx)|*.xlsx",
            DefaultExt = ".xlsx",
            FileName = $"{SelectedReportType.DisplayName}.xlsx"
        };

        if (dialog.ShowDialog() != true) return;

        IsLoading = true;
        StatusMessage = "正在导出...";

        try
        {
            var url = BuildReportUrl(true);
            var data = await _api.GetByteArrayAsync(url);
            await File.WriteAllBytesAsync(dialog.FileName, data);
            StatusMessage = $"已导出: {dialog.FileName}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"导出失败: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private string BuildReportUrl(bool forExport)
    {
        if (SelectedReportType == null) return "";

        var basePath = forExport
            ? $"api/reports/export/{SelectedReportType.ExportType}"
            : $"api/reports/{SelectedReportType.ApiPath}";

        var parts = new List<string>();

        if (StartDate.HasValue)
            parts.Add($"startDate={StartDate.Value:yyyy-MM-dd}");
        if (EndDate.HasValue)
            parts.Add($"endDate={EndDate.Value:yyyy-MM-dd}");
        if (SelectedSupplier != null)
            parts.Add($"supplierId={SelectedSupplier.Id}");
        if (SelectedCustomer != null)
            parts.Add($"customerId={SelectedCustomer.Id}");
        if (SelectedWarehouse != null)
            parts.Add($"warehouseId={SelectedWarehouse.Id}");
        if (SelectedYear != "全部" && int.TryParse(SelectedYear, out var year))
            parts.Add($"year={year}");
        if (SelectedMonth != "全部" && int.TryParse(SelectedMonth.Replace("月", ""), out var month))
            parts.Add($"month={month}");

        return parts.Count > 0
            ? $"{basePath}?{string.Join("&", parts)}"
            : basePath;
    }

    private DataTable JsonToDataTable(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var table = new DataTable();

        void AddColumns(JsonElement element)
        {
            foreach (var prop in element.EnumerateObject())
            {
                var colName = ColumnNames.TryGetValue(prop.Name, out var cn) ? cn : prop.Name;
                if (!table.Columns.Contains(colName))
                    table.Columns.Add(colName, typeof(string));
            }
        }

        void AddRow(JsonElement element)
        {
            var row = table.NewRow();
            foreach (var prop in element.EnumerateObject())
            {
                var colName = ColumnNames.TryGetValue(prop.Name, out var cn) ? cn : prop.Name;
                if (table.Columns.Contains(colName))
                    row[colName] = prop.Value.ValueKind == JsonValueKind.Null ? "" : prop.Value.ToString();
            }
            table.Rows.Add(row);
        }

        if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (table.Columns.Count == 0) AddColumns(item);
                AddRow(item);
            }
        }
        else if (doc.RootElement.ValueKind == JsonValueKind.Object)
        {
            AddColumns(doc.RootElement);
            AddRow(doc.RootElement);
        }

        return table;
    }
}

public class ReportTypeItem
{
    public string ExportType { get; }
    public string ApiPath { get; }
    public string DisplayName { get; }

    public ReportTypeItem(string exportType, string apiPath, string displayName)
    {
        ExportType = exportType;
        ApiPath = apiPath;
        DisplayName = displayName;
    }

    public override bool Equals(object? obj) =>
        obj is ReportTypeItem other && other.ExportType == ExportType;
    public override int GetHashCode() => ExportType.GetHashCode();
}
