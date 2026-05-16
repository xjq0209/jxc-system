using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;
using Microsoft.Win32;

namespace JxcClient.ViewModels;

public partial class ContractsViewModel : ObservableObject
{
    private readonly ApiClient _api;

    // List
    [ObservableProperty] private ObservableCollection<ContractDto> _contracts = new();
    [ObservableProperty] private ContractDto? _selectedContract;
    [ObservableProperty] private string _searchKeyword = "";

    // Edit form
    [ObservableProperty] private ContractDto _editContract = new();
    [ObservableProperty] private bool _isEditing;

    // Dropdown data
    [ObservableProperty] private ObservableCollection<CustomerLiteDto> _customers = new();
    [ObservableProperty] private ObservableCollection<ContractTemplateLiteDto> _templates = new();
    [ObservableProperty] private ObservableCollection<ProductLiteDto> _products = new();

    // Dropdown selections
    [ObservableProperty] private CustomerLiteDto? _selectedCustomer;
    [ObservableProperty] private ContractTemplateLiteDto? _selectedTemplate;
    [ObservableProperty] private ProductLiteDto? _selectedProduct;

    // Product lines for edit
    [ObservableProperty] private ObservableCollection<ContractProductLineDto> _editProductLines = new();
    [ObservableProperty] private ContractProductLineDto? _selectedProductLine;

    public ContractsViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    public async Task Load()
    {
        var list = await _api.GetListAsync<ContractDto>("api/contracts");
        Contracts = new ObservableCollection<ContractDto>(list);
    }

    [RelayCommand]
    private async Task Search()
    {
        var list = await _api.GetListAsync<ContractDto>(
            $"api/contracts?keyword={Uri.EscapeDataString(SearchKeyword)}");
        Contracts = new ObservableCollection<ContractDto>(list);
    }

    [RelayCommand]
    private async Task Add()
    {
        EditContract = new ContractDto();
        EditProductLines = new ObservableCollection<ContractProductLineDto>();
        SelectedCustomer = null;
        SelectedTemplate = null;
        await LoadReferences();
        IsEditing = true;
    }

    [RelayCommand]
    private async Task Edit()
    {
        if (SelectedContract == null) return;
        EditContract = new ContractDto
        {
            Id = SelectedContract.Id,
            Code = SelectedContract.Code,
            TemplateId = SelectedContract.TemplateId,
            Type = SelectedContract.Type,
            CustomerId = SelectedContract.CustomerId,
            CustomerName = SelectedContract.CustomerName,
            Products = SelectedContract.Products,
            TotalAmount = SelectedContract.TotalAmount,
            Status = SelectedContract.Status,
            SignDate = SelectedContract.SignDate,
            StartDate = SelectedContract.StartDate,
            EndDate = SelectedContract.EndDate
        };

        await LoadReferences();

        // Restore dropdown selections
        SelectedCustomer = Customers.FirstOrDefault(c => c.Id == EditContract.CustomerId);
        SelectedTemplate = Templates.FirstOrDefault(t => t.Id == EditContract.TemplateId);

        // Deserialize product lines
        try
        {
            var lines = JsonSerializer.Deserialize<List<ContractProductLineDto>>(EditContract.Products);
            EditProductLines = lines != null
                ? new ObservableCollection<ContractProductLineDto>(lines)
                : new ObservableCollection<ContractProductLineDto>();
        }
        catch
        {
            EditProductLines = new ObservableCollection<ContractProductLineDto>();
        }

        IsEditing = true;
    }

    [RelayCommand]
    private async Task Save()
    {
        // Sync dropdown selections to edit DTO
        EditContract.CustomerId = SelectedCustomer?.Id ?? 0;
        EditContract.CustomerName = SelectedCustomer?.Name ?? "";
        EditContract.TemplateId = SelectedTemplate?.Id ?? 0;

        // Serialize product lines and recalculate total
        RecalculateTotalAmount();
        EditContract.Products = JsonSerializer.Serialize(EditProductLines);

        if (EditContract.Id == 0)
            await _api.PostAsync<ContractDto>("api/contracts", EditContract);
        else
            await _api.PutAsync($"api/contracts/{EditContract.Id}", EditContract);

        IsEditing = false;
        await Load();
    }

    [RelayCommand]
    private void Cancel() => IsEditing = false;

    [RelayCommand]
    private async Task Delete()
    {
        if (SelectedContract == null) return;
        await _api.DeleteAsync($"api/contracts/{SelectedContract.Id}");
        await Load();
    }

    [RelayCommand]
    private async Task GeneratePdf()
    {
        if (SelectedContract == null) return;

        var dlg = new SaveFileDialog
        {
            FileName = $"Contract_{SelectedContract.Code}.pdf",
            DefaultExt = ".pdf",
            Filter = "PDF Files (*.pdf)|*.pdf|All Files (*.*)|*.*"
        };

        if (dlg.ShowDialog() != true) return;

        var bytes = await _api.GetByteArrayAsync($"api/contracts/{SelectedContract.Id}/pdf");
        await System.IO.File.WriteAllBytesAsync(dlg.FileName, bytes);
    }

    [RelayCommand]
    private void AddProductLine()
    {
        if (SelectedProduct == null) return;

        // Check if product already exists in lines
        var existing = EditProductLines.FirstOrDefault(p => p.ProductId == SelectedProduct.Id);
        if (existing != null)
        {
            existing.Quantity += 1;
            existing.Amount = existing.Quantity * existing.Price;
        }
        else
        {
            var line = new ContractProductLineDto
            {
                ProductId = SelectedProduct.Id,
                Name = SelectedProduct.Name,
                Spec = SelectedProduct.Spec,
                Quantity = 1,
                Price = SelectedProduct.Price,
                Amount = SelectedProduct.Price
            };
            EditProductLines.Add(line);
        }

        RecalculateTotalAmount();
        OnPropertyChanged(nameof(EditProductLines));
    }

    [RelayCommand]
    private void RemoveProductLine()
    {
        if (SelectedProductLine == null) return;
        EditProductLines.Remove(SelectedProductLine);
        RecalculateTotalAmount();
        OnPropertyChanged(nameof(EditProductLines));
    }

    private void RecalculateTotalAmount()
    {
        foreach (var line in EditProductLines)
            line.Amount = line.Quantity * line.Price;
        EditContract.TotalAmount = EditProductLines.Sum(l => l.Amount);
    }

    [RelayCommand]
    private async Task LoadReferences()
    {
        var customers = await _api.GetListAsync<CustomerLiteDto>("api/customers");
        Customers = new ObservableCollection<CustomerLiteDto>(customers);

        var templates = await _api.GetListAsync<ContractTemplateLiteDto>("api/contract-templates");
        Templates = new ObservableCollection<ContractTemplateLiteDto>(templates);

        var products = await _api.GetListAsync<ProductLiteDto>("api/products");
        Products = new ObservableCollection<ProductLiteDto>(products);
    }
}

// DTOs

public class ContractDto
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public int TemplateId { get; set; }
    public int Type { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string Products { get; set; } = "";
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = "";
    public DateTime? SignDate { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}

public class ContractProductLineDto
{
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public string Spec { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Amount { get; set; }
}

public class CustomerLiteDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    public override bool Equals(object? obj) =>
        obj is CustomerLiteDto other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}

public class ProductLiteDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Spec { get; set; } = "";
    public decimal Price { get; set; }

    public override bool Equals(object? obj) =>
        obj is ProductLiteDto other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}

public class ContractTemplateLiteDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    public override bool Equals(object? obj) =>
        obj is ContractTemplateLiteDto other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}
