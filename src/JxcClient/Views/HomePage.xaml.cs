using System.Windows;
using System.Windows.Controls;
using JxcClient.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace JxcClient.Views;

public partial class HomePage : UserControl
{
    public HomePage()
    {
        InitializeComponent();
    }

    private static MainViewModel GetMainVM() =>
        App.Services.GetRequiredService<MainViewModel>();

    private void ProductCard_Click(object sender, RoutedEventArgs e) =>
        GetMainVM().NavigateProductsCommand.Execute(null);

    private void CustomerCard_Click(object sender, RoutedEventArgs e) =>
        GetMainVM().NavigateCustomersCommand.Execute(null);

    private void SupplierCard_Click(object sender, RoutedEventArgs e) =>
        GetMainVM().NavigateSuppliersCommand.Execute(null);

    private void ContractCard_Click(object sender, RoutedEventArgs e) =>
        GetMainVM().NavigateContractsCommand.Execute(null);

    private void PurchaseCard_Click(object sender, RoutedEventArgs e) =>
        GetMainVM().NavigatePurchaseCommand.Execute(null);

    private void SalesCard_Click(object sender, RoutedEventArgs e) =>
        GetMainVM().NavigateSalesCommand.Execute(null);

    private void InventoryCard_Click(object sender, RoutedEventArgs e) =>
        GetMainVM().NavigateInventoryCommand.Execute(null);

    private void ReportCard_Click(object sender, RoutedEventArgs e) =>
        GetMainVM().NavigateReportsCommand.Execute(null);

    private void AuditCard_Click(object sender, RoutedEventArgs e) =>
        GetMainVM().NavigateAuditLogsCommand.Execute(null);
}
