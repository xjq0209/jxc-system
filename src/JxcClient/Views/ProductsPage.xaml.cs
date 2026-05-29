using System.Windows.Controls;
using System.Windows.Input;
using JxcClient.ViewModels;

namespace JxcClient.Views;

public partial class ProductsPage : UserControl
{
    public ProductsPage()
    {
        InitializeComponent();
    }

    private void ProductsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is ProductsViewModel vm && vm.SelectedProduct != null)
        {
            vm.EditCommand.Execute(null);
        }
    }
}
