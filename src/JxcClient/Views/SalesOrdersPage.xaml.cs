using System.Windows.Controls;
using System.Windows.Input;
using JxcClient.ViewModels;

namespace JxcClient.Views;

public partial class SalesOrdersPage : UserControl
{
    public SalesOrdersPage()
    {
        InitializeComponent();
    }

    private void OrdersGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is SalesOrdersViewModel vm && vm.SelectedOrder != null)
        {
            vm.EditCommand.Execute(null);
        }
    }
}
