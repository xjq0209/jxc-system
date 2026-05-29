using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class AuditLogsViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private ObservableCollection<AuditLogDto> _logs = new();
    [ObservableProperty] private AuditLogDto? _selectedLog;

    // Filters
    [ObservableProperty] private string _filterUserId = "";
    [ObservableProperty] private string _filterEntityType = "";
    [ObservableProperty] private DateTime? _filterStartDate;
    [ObservableProperty] private DateTime? _filterEndDate;

    public AuditLogsViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    public async Task Load()
    {
        var url = "api/audit-logs";
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(FilterUserId) && int.TryParse(FilterUserId, out var uid))
            parts.Add($"userId={uid}");
        if (!string.IsNullOrWhiteSpace(FilterEntityType))
            parts.Add($"entityType={Uri.EscapeDataString(FilterEntityType)}");
        if (FilterStartDate.HasValue)
            parts.Add($"startDate={FilterStartDate.Value:yyyy-MM-dd}");
        if (FilterEndDate.HasValue)
            parts.Add($"endDate={FilterEndDate.Value:yyyy-MM-dd}");

        if (parts.Count > 0)
            url += "?" + string.Join("&", parts);

        var list = await _api.GetPaginatedListAsync<AuditLogDto>(url);
        Logs = new ObservableCollection<AuditLogDto>(list);
    }

    [RelayCommand]
    private async Task Search() => await Load();

    [RelayCommand]
    private void ClearFilters()
    {
        FilterUserId = "";
        FilterEntityType = "";
        FilterStartDate = null;
        FilterEndDate = null;
    }
}

public class AuditLogDto
{
    public int Id { get; set; }
    public string UserName { get; set; } = "";
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public int EntityId { get; set; }
    public string Detail { get; set; } = "{}";
    public string IpAddress { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
