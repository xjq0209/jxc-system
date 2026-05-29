using System.Windows.Controls;
using System.Windows.Input;
using JxcClient.ViewModels;

namespace JxcClient.Views;

public partial class PurchaseOrdersPage : UserControl
{
    public PurchaseOrdersPage()
    {
        InitializeComponent();
    }

    private void PurchaseOrdersGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is PurchaseOrdersViewModel vm && vm.SelectedOrder != null)
        {
            vm.EditCommand.Execute(null);
        }
    }
}
