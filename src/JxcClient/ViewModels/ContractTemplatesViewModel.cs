using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class ContractTemplatesViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private ObservableCollection<ContractTemplateDto> _templates = new();
    [ObservableProperty] private ContractTemplateDto? _selectedTemplate;
    [ObservableProperty] private ContractTemplateDto _editTemplate = new();
    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private string _searchKeyword = "";

    public ContractTemplatesViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    public async Task Load()
    {
        var list = await _api.GetListAsync<ContractTemplateDto>("api/contract-templates");
        Templates = new ObservableCollection<ContractTemplateDto>(list);
    }

    [RelayCommand]
    private async Task Search()
    {
        var list = await _api.GetListAsync<ContractTemplateDto>(
            $"api/contract-templates?keyword={Uri.EscapeDataString(SearchKeyword)}");
        Templates = new ObservableCollection<ContractTemplateDto>(list);
    }

    [RelayCommand]
    private void Add()
    {
        EditTemplate = new ContractTemplateDto();
        IsEditing = true;
    }

    [RelayCommand]
    private void Edit()
    {
        if (SelectedTemplate == null) return;
        EditTemplate = new ContractTemplateDto
        {
            Id = SelectedTemplate.Id,
            Name = SelectedTemplate.Name,
            Type = SelectedTemplate.Type,
            Content = SelectedTemplate.Content,
            IsActive = SelectedTemplate.IsActive
        };
        IsEditing = true;
    }

    [RelayCommand]
    private async Task Save()
    {
        if (EditTemplate.Id == 0)
            await _api.PostAsync<ContractTemplateDto>("api/contract-templates", EditTemplate);
        else
            await _api.PutAsync($"api/contract-templates/{EditTemplate.Id}", EditTemplate);
        IsEditing = false;
        await Load();
    }

    [RelayCommand]
    private void Cancel() => IsEditing = false;

    [RelayCommand]
    private async Task Delete()
    {
        if (SelectedTemplate == null) return;
        await _api.DeleteAsync($"api/contract-templates/{SelectedTemplate.Id}");
        await Load();
    }
}

public class ContractTemplateDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Type { get; set; }
    public string Content { get; set; } = "";
    public bool IsActive { get; set; }
}
