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

    // Status filter
    public ObservableCollection<KeyValuePair<int?, string>> Statuses { get; } = new()
    {
        new(null, "全部状态"), new(0, "草稿"), new(1, "已签"), new(2, "完成"), new(3, "终止")
    };
    [ObservableProperty] private KeyValuePair<int?, string> _selectedStatus = new(null, "全部状态");

    // Edit form
    [ObservableProperty] private ContractDto _editContract = new();
    [ObservableProperty] private decimal _editTotalAmount;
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

    partial void OnSelectedStatusChanged(KeyValuePair<int?, string> value) => LoadCommand.Execute(null);

    [RelayCommand]
    public async Task Load()
    {
        var url = "api/contracts";
        if (SelectedStatus.Key != null) url += $"?status={SelectedStatus.Key}";
        var list = await _api.GetPaginatedListAsync<ContractDto>(url);
        Contracts = new ObservableCollection<ContractDto>(list);
    }

    [RelayCommand]
    private async Task Search()
    {
        var url = "api/contracts";
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(SearchKeyword)) parts.Add($"keyword={Uri.EscapeDataString(SearchKeyword)}");
        if (SelectedStatus.Key != null) parts.Add($"status={SelectedStatus.Key}");
        if (parts.Count > 0) url += "?" + string.Join("&", parts);
        var list = await _api.GetPaginatedListAsync<ContractDto>(url);
        Contracts = new ObservableCollection<ContractDto>(list);
    }

    [RelayCommand]
    private async Task Add()
    {
        try
        {
            EditContract = new ContractDto();
            EditProductLines = new ObservableCollection<ContractProductLineDto>();
            SubscribeProductLines();
            SelectedCustomer = null;
            SelectedTemplate = null;
            await LoadReferences();
            IsEditing = true;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show("打开新增失败: " + ex.Message, "错误",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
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
        EditContract.TemplateId = SelectedTemplate?.Id ?? 0;

        // Serialize product lines and recalculate total
        RecalculateTotalAmount();
        EditContract.TotalAmount = EditTotalAmount;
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
        }
        else
        {
            var line = new ContractProductLineDto
            {
                ProductId = SelectedProduct.Id,
                Name = SelectedProduct.Name,
                Spec = SelectedProduct.Spec,
                Quantity = 1,
                Price = SelectedProduct.Price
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
        EditTotalAmount = EditProductLines.Sum(l => l.Amount);
    }

    private void SubscribeProductLines()
    {
        void OnChanged(object? s, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ContractProductLineDto.Amount))
                RecalculateTotalAmount();
        }
        EditProductLines.CollectionChanged += (_, e) =>
        {
            if (e.NewItems != null)
                foreach (ContractProductLineDto item in e.NewItems)
                    item.PropertyChanged += OnChanged;
            if (e.OldItems != null)
                foreach (ContractProductLineDto item in e.OldItems)
                    item.PropertyChanged -= OnChanged;
            RecalculateTotalAmount();
        };
    }

    [RelayCommand]
    private async Task LoadReferences()
    {
        var customers = await _api.GetPaginatedListAsync<CustomerLiteDto>("api/customers?pageSize=200");
        Customers = new ObservableCollection<CustomerLiteDto>(customers);

        var templates = await _api.GetListAsync<ContractTemplateLiteDto>("api/contract-templates");
        Templates = new ObservableCollection<ContractTemplateLiteDto>(templates);

        var products = await _api.GetPaginatedListAsync<ProductLiteDto>("api/products?pageSize=200");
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
    public int Status { get; set; }
    public string StatusDisplay => Status switch { 0 => "草稿", 1 => "已签", 2 => "完成", 3 => "终止", _ => Status.ToString() };
    public DateTime? SignDate { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}

public class ContractProductLineDto : System.ComponentModel.INotifyPropertyChanged
{
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    private int _productId;
    public int ProductId { get => _productId; set { _productId = value; Notify(); } }
    private string _name = "";
    public string Name { get => _name; set { _name = value; Notify(); } }
    private string _spec = "";
    public string Spec { get => _spec; set { _spec = value; Notify(); } }
    private decimal _quantity;
    public decimal Quantity { get => _quantity; set { _quantity = value; Recalc(); Notify(); } }
    private decimal _price;
    public decimal Price { get => _price; set { _price = value; Recalc(); Notify(); } }
    private decimal _amount;
    public decimal Amount { get => _amount; private set { _amount = value; Notify(); } }

    private void Recalc() { Amount = Quantity * Price; }
    private void Notify([System.Runtime.CompilerServices.CallerMemberName] string? n = null)
        => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(n));
}

public class ContractTemplateLiteDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    public override bool Equals(object? obj) =>
        obj is ContractTemplateLiteDto other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();
}
