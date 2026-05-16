using System.Windows;
using JxcClient.ViewModels;

namespace JxcClient;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
    }

    private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is LoginViewModel vm)
        {
            vm.Password = ((System.Windows.Controls.PasswordBox)sender).Password;
        }
    }
}
