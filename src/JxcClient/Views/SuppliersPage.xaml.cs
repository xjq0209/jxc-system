using System.Windows.Controls;
using System.Windows.Input;
using JxcClient.ViewModels;

namespace JxcClient.Views;

public partial class SuppliersPage : UserControl
{
    public SuppliersPage()
    {
        InitializeComponent();
    }

    private void SuppliersGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is SuppliersViewModel vm && vm.SelectedSupplier != null)
        {
            vm.EditCommand.Execute(null);
        }
    }
}
