using System.Windows.Controls;
using System.Windows.Input;
using JxcClient.ViewModels;

namespace JxcClient.Views;

public partial class CustomersPage : UserControl
{
    public CustomersPage()
    {
        InitializeComponent();
    }

    private void CustomersGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CustomersViewModel vm && vm.SelectedCustomer != null)
        {
            vm.EditCommand.Execute(null);
        }
    }
}
