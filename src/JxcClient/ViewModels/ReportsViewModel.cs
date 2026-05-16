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
    [ObservableProperty] private ObservableCollection<ReportTypeItem> _reportTypes = new();
    [ObservableProperty] private ReportTypeItem? _selectedReportType;

    // Date filters
    [ObservableProperty] private DateTime? _startDate;
    [ObservableProperty] private DateTime? _endDate;

    // Additional filters
    [ObservableProperty] private string _supplierIdText = "";
    [ObservableProperty] private string _customerIdText = "";
    [ObservableProperty] private string _warehouseIdText = "";
    [ObservableProperty] private string _yearText = DateTime.Now.Year.ToString();
    [ObservableProperty] private string _monthText = "";

    // Results
    [ObservableProperty] private DataTable? _resultsTable;
    [ObservableProperty] private string _resultTitle = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _isLoading;

    // ResultsView for DataGrid binding
    public DataView? ResultsView => ResultsTable?.DefaultView;

    public ReportsViewModel(ApiClient api)
    {
        _api = api;

        ReportTypes = new ObservableCollection<ReportTypeItem>
        {
            new("purchase", "purchase-summary", "采购汇总"),
            new("sales", "sales-summary", "销售汇总"),
            new("profit", "sales-profit", "销售利润分析"),
            new("inventory", "inventory-monthly", "库存月度报表"),
            new("receivables", "receivables", "应收帐款"),
            new("payables", "payables", "应付帐款")
        };

        SelectedReportType = ReportTypes[0];
    }

    partial void OnResultsTableChanged(DataTable? value)
    {
        OnPropertyChanged(nameof(ResultsView));
    }

    [RelayCommand]
    public async Task Load()
    {
        if (SelectedReportType == null)
        {
            StatusMessage = "Please select a report type.";
            return;
        }

        IsLoading = true;
        StatusMessage = "";
        ResultTitle = SelectedReportType.DisplayName;

        try
        {
            var url = BuildReportUrl(forExport: false);
            var json = await _api.GetStringAsync(url);
            ResultsTable = JsonToDataTable(json);
            StatusMessage = ResultsTable.Rows.Count > 0
                ? $"Loaded {ResultsTable.Rows.Count} record(s)."
                : "No data found.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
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
            StatusMessage = "Please select a report type.";
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "Excel Files (*.xlsx)|*.xlsx",
            DefaultExt = ".xlsx",
            FileName = $"{SelectedReportType.ExportType}-report.xlsx"
        };

        if (dialog.ShowDialog() != true)
            return;

        IsLoading = true;
        StatusMessage = "Exporting...";

        try
        {
            var url = BuildReportUrl(forExport: true);
            var data = await _api.GetByteArrayAsync(url);
            await File.WriteAllBytesAsync(dialog.FileName, data);
            StatusMessage = $"Exported to: {dialog.FileName}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Export error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private string BuildReportUrl(bool forExport)
    {
        if (SelectedReportType == null)
            return "";

        var basePath = forExport
            ? $"api/reports/export/{SelectedReportType.ExportType}"
            : $"api/reports/{SelectedReportType.ApiPath}";

        var parts = new List<string>();

        if (StartDate.HasValue)
            parts.Add($"startDate={StartDate.Value:yyyy-MM-dd}");
        if (EndDate.HasValue)
            parts.Add($"endDate={EndDate.Value:yyyy-MM-dd}");
        if (int.TryParse(SupplierIdText, out var supplierId))
            parts.Add($"supplierId={supplierId}");
        if (int.TryParse(CustomerIdText, out var customerId))
            parts.Add($"customerId={customerId}");
        if (int.TryParse(WarehouseIdText, out var warehouseId))
            parts.Add($"warehouseId={warehouseId}");
        if (int.TryParse(YearText, out var year))
            parts.Add($"year={year}");
        if (int.TryParse(MonthText, out var month))
            parts.Add($"month={month}");

        return parts.Count > 0
            ? $"{basePath}?{string.Join("&", parts)}"
            : basePath;
    }

    private static DataTable JsonToDataTable(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var table = new DataTable();

        void AddColumns(JsonElement element)
        {
            foreach (var prop in element.EnumerateObject())
            {
                if (!table.Columns.Contains(prop.Name))
                    table.Columns.Add(prop.Name, typeof(string));
            }
        }

        void AddRow(JsonElement element)
        {
            var row = table.NewRow();
            foreach (var prop in element.EnumerateObject())
            {
                if (table.Columns.Contains(prop.Name))
                    row[prop.Name] = prop.Value.ValueKind == JsonValueKind.Null
                        ? ""
                        : prop.Value.ToString();
            }
            table.Rows.Add(row);
        }

        if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (table.Columns.Count == 0)
                    AddColumns(item);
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
