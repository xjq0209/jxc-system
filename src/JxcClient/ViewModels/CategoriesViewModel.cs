using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class CategoriesViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private string _statusMessage = "";

    [ObservableProperty] private ObservableCollection<CategoryDto> _categories = new();
    [ObservableProperty] private CategoryDto? _selectedCategory;
    [ObservableProperty] private CategoryDto _editCategory = new();
    [ObservableProperty] private bool _isEditing;

    public CategoriesViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    public async Task Load()
    {
        var list = await _api.GetListAsync<CategoryDto>("api/categories");
        Categories = new ObservableCollection<CategoryDto>(list);
        StatusMessage = $"共 {list.Count} 条";
    }

    [RelayCommand]
    private void Add()
    {
        EditCategory = new CategoryDto();
        IsEditing = true;
    }

    [RelayCommand]
    private void Edit()
    {
        if (SelectedCategory == null) return;
        EditCategory = new CategoryDto
        {
            Id = SelectedCategory.Id,
            Code = SelectedCategory.Code,
            Name = SelectedCategory.Name,
            ParentId = SelectedCategory.ParentId
        };
        IsEditing = true;
    }

    [RelayCommand]
    private async Task Save()
    {
        if (EditCategory.Id == 0)
            await _api.PostAsync<CategoryDto>("api/categories", EditCategory);
        else
            await _api.PutAsync($"api/categories/{EditCategory.Id}", EditCategory);
        IsEditing = false;
        await Load();
    }

    [RelayCommand]
    private void Cancel() => IsEditing = false;

    [RelayCommand]
    private async Task Delete()
    {
        if (SelectedCategory == null) return;
        await _api.DeleteAsync($"api/categories/{SelectedCategory.Id}");
        await Load();
    }
}

public class CategoryDto
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int? ParentId { get; set; }
}
