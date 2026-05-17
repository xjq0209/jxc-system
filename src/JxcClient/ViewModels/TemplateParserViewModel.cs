using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;
using Microsoft.Win32;

namespace JxcClient.ViewModels;

public partial class TemplateParserViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private ObservableCollection<VariableItem> _foundVariables = new();
    [ObservableProperty] private ObservableCollection<ExcelSheetInfo> _excelSheets = new();
    [ObservableProperty] private string _uploadedFileName = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _isWordTemplate;
    [ObservableProperty] private bool _isExcelTemplate;
    [ObservableProperty] private bool _hasResult;

    // Fill parameters
    [ObservableProperty] private string _customerIdText = "";
    [ObservableProperty] private string _contractIdText = "";
    [ObservableProperty] private string _orderIdText = "";

    public TemplateParserViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    private async Task UploadAndParse()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Office Files (*.docx;*.xlsx)|*.docx;*.xlsx|Word (*.docx)|*.docx|Excel (*.xlsx)|*.xlsx",
            Title = "选择模板文件"
        };
        if (dialog.ShowDialog() != true) return;

        UploadedFileName = Path.GetFileName(dialog.FileName);
        StatusMessage = "正在解析...";
        HasResult = false;
        IsWordTemplate = false;
        IsExcelTemplate = false;

        try
        {
            var ext = Path.GetExtension(dialog.FileName).ToLower();
            if (ext == ".docx")
            {
                IsWordTemplate = true;
                var result = await UploadAndPostAsync<ParseWordResult>(
                    "api/templates/parse-word", dialog.FileName);
                if (result != null)
                {
                    FoundVariables = new ObservableCollection<VariableItem>(
                        result.suggestions?.Select(s => new VariableItem
                        {
                            Variable = "{{" + s.Variable + "}}",
                            Source = s.SuggestedSource
                        }) ?? new List<VariableItem>());
                    StatusMessage = $"识别到 {result.count} 个变量";
                    HasResult = true;
                }
            }
            else if (ext == ".xlsx")
            {
                IsExcelTemplate = true;
                var result = await UploadAndPostAsync<ParseExcelResult>(
                    "api/templates/parse-excel", dialog.FileName);
                if (result != null && result.sheets != null)
                {
                    ExcelSheets = new ObservableCollection<ExcelSheetInfo>(
                        result.sheets.Select(s => new ExcelSheetInfo
                        {
                            SheetName = s.sheetName,
                            RowCount = s.rowCount,
                            Headers = string.Join(", ", s.headers ?? new List<string>()),
                            Source = s.suggestedSource
                        }));
                    StatusMessage = $"识别到 {result.count} 个工作表";
                    HasResult = true;
                }
            }
        }
        catch (Exception ex)
        {
            StatusMessage = "解析失败: " + ex.Message;
        }
    }

    [RelayCommand]
    private async Task FillAndDownload()
    {
        if (string.IsNullOrEmpty(UploadedFileName))
        {
            StatusMessage = "请先上传模板";
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = IsWordTemplate ? "Word (*.docx)|*.docx" : "Excel (*.xlsx)|*.xlsx",
            FileName = Path.GetFileNameWithoutExtension(UploadedFileName) + "_filled" +
                       (IsWordTemplate ? ".docx" : ".xlsx")
        };
        if (dialog.ShowDialog() != true) return;

        StatusMessage = "正在生成...";

        try
        {
            // Build query params
            var queryParts = new List<string>();
            if (int.TryParse(CustomerIdText, out int cid)) queryParts.Add($"customerId={cid}");
            if (int.TryParse(ContractIdText, out int ctid)) queryParts.Add($"contractId={ctid}");
            if (int.TryParse(OrderIdText, out int oid)) queryParts.Add($"orderId={oid}");
            var query = queryParts.Count > 0 ? "?" + string.Join("&", queryParts) : "";

            var endpoint = IsWordTemplate
                ? $"api/templates/fill-word{query}"
                : $"api/templates/fill-excel{query}";

            var data = await UploadAndGetBytesAsync(endpoint, UploadedFileName);
            await File.WriteAllBytesAsync(dialog.FileName, data);
            StatusMessage = "已保存: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            StatusMessage = "生成失败: " + ex.Message;
        }
    }

    private async Task<T?> UploadAndPostAsync<T>(string url, string filePath)
    {
        return await _api.PostFileAsync<T>(url, filePath);
    }

    private async Task<byte[]> UploadAndGetBytesAsync(string url, string filePath)
    {
        return await _api.PostFileGetBytesAsync(url, filePath);
    }

    // DTOs for JSON deserialization
    public class ParseWordResult
    {
        public List<string>? variables { get; set; }
        public List<VariableSuggestionDto>? suggestions { get; set; }
        public int count { get; set; }
    }

    public class VariableSuggestionDto
    {
        public string Variable { get; set; } = "";
        public string SuggestedSource { get; set; } = "";
    }

    public class ParseExcelResult
    {
        public List<ExcelSheetDto>? sheets { get; set; }
        public int count { get; set; }
    }

    public class ExcelSheetDto
    {
        public string sheetName { get; set; } = "";
        public int rowCount { get; set; }
        public List<string>? headers { get; set; }
        public string suggestedSource { get; set; } = "";
    }
}

public class VariableItem
{
    public string Variable { get; set; } = "";
    public string Source { get; set; } = "";
}

public class ExcelSheetInfo
{
    public string SheetName { get; set; } = "";
    public int RowCount { get; set; }
    public string Headers { get; set; } = "";
    public string Source { get; set; } = "";
}
