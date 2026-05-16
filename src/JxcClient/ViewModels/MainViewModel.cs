using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private object? _currentPage;
    [ObservableProperty] private string _pageTitle = "首页";

    public MainViewModel(ApiClient api) { _api = api; }

    [RelayCommand] private void NavigateHome() { CurrentPage = null; PageTitle = "首页"; }
    [RelayCommand] private void NavigateProducts() { PageTitle = "商品管理"; }
    [RelayCommand] private void NavigateCustomers() { PageTitle = "客户/供应商"; }
    [RelayCommand] private void NavigateContracts() { PageTitle = "合同管理"; }
    [RelayCommand] private void NavigatePurchase() { PageTitle = "进货管理"; }
    [RelayCommand] private void NavigateSales() { PageTitle = "销售管理"; }
    [RelayCommand] private void NavigateInventory() { PageTitle = "库存管理"; }
    [RelayCommand] private void NavigateReports() { PageTitle = "财务报表"; }
}
