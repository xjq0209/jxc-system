using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class UsersViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private ObservableCollection<UserManageDto> _users = new();
    [ObservableProperty] private UserManageDto? _selectedUser;

    public UsersViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    public async Task Load()
    {
        try
        {
            StatusMessage = "加载中...";
            var list = await _api.GetListAsync<UserManageDto>("api/users");
            Users = new ObservableCollection<UserManageDto>(list);
            StatusMessage = $"共 {list.Count} 个用户";
        }
        catch (Exception ex)
        {
            Users = new ObservableCollection<UserManageDto>();
            StatusMessage = $"加载失败: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task Delete()
    {
        if (SelectedUser == null)
        {
            System.Windows.MessageBox.Show("请先选中一个用户", "提示");
            return;
        }
        var result = System.Windows.MessageBox.Show(
            $"确定要删除用户「{SelectedUser.Username}」吗？", "确认删除",
            System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
        if (result != System.Windows.MessageBoxResult.Yes) return;
        try
        {
            await _api.DeleteAsync($"api/users/{SelectedUser.Id}");
            StatusMessage = "已删除";
            await Load();
        }
        catch (Exception ex)
        {
            StatusMessage = $"删除失败: {ex.Message}";
            System.Windows.MessageBox.Show("删除失败: " + ex.Message, "错误",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private async Task Add()
    {
        try
        {
            var dialog = new System.Windows.Window
            {
                Title = "新增用户", Width = 380, Height = 340,
                WindowStartupLocation = System.Windows.WindowStartupLocation.CenterScreen,
                ResizeMode = System.Windows.ResizeMode.NoResize
            };
            var sp = new System.Windows.Controls.StackPanel { Margin = new System.Windows.Thickness(20) };

            sp.Children.Add(new System.Windows.Controls.TextBlock { Text = "用户名", Margin = new System.Windows.Thickness(0, 0, 0, 2) });
            var tbUser = new System.Windows.Controls.TextBox { Height = 28 };
            sp.Children.Add(tbUser);

            sp.Children.Add(new System.Windows.Controls.TextBlock { Text = "密码（至少6位）", Margin = new System.Windows.Thickness(0, 8, 0, 2) });
            var tbPwd = new System.Windows.Controls.PasswordBox { Height = 28 };
            sp.Children.Add(tbPwd);

            sp.Children.Add(new System.Windows.Controls.TextBlock { Text = "显示名称", Margin = new System.Windows.Thickness(0, 8, 0, 2) });
            var tbName = new System.Windows.Controls.TextBox { Height = 28 };
            sp.Children.Add(tbName);

            sp.Children.Add(new System.Windows.Controls.TextBlock { Text = "角色（1管理员 2采购员 3销售员 4仓管员 5财务）", Margin = new System.Windows.Thickness(0, 8, 0, 2), FontSize = 11 });
            var tbRole = new System.Windows.Controls.TextBox { Height = 28, Text = "2" };
            sp.Children.Add(tbRole);

            var cbActive = new System.Windows.Controls.CheckBox { Content = "启用", IsChecked = true, Margin = new System.Windows.Thickness(0, 8, 0, 0) };
            sp.Children.Add(cbActive);

            var btnPanel = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new System.Windows.Thickness(0, 12, 0, 0) };
            var okBtn = new System.Windows.Controls.Button { Content = "确定", Width = 70, Height = 30, IsDefault = true };
            var cancelBtn = new System.Windows.Controls.Button { Content = "取消", Width = 70, Height = 30, Margin = new System.Windows.Thickness(8, 0, 0, 0), IsCancel = true };
            btnPanel.Children.Add(okBtn); btnPanel.Children.Add(cancelBtn);
            sp.Children.Add(btnPanel);
            dialog.Content = sp;

            var tcs = new System.Threading.Tasks.TaskCompletionSource<bool>();
            okBtn.Click += (_, _) => { tcs.TrySetResult(true); dialog.Close(); };
            cancelBtn.Click += (_, _) => { tcs.TrySetResult(false); dialog.Close(); };
            dialog.Closed += (_, _) => tcs.TrySetResult(false);
            dialog.ShowDialog();

            if (!tcs.Task.Result) return;

            if (string.IsNullOrWhiteSpace(tbUser.Text)) { System.Windows.MessageBox.Show("用户名不能为空"); return; }
            if (string.IsNullOrWhiteSpace(tbPwd.Password) || tbPwd.Password.Length < 6) { System.Windows.MessageBox.Show("密码至少6位"); return; }
            if (!int.TryParse(tbRole.Text, out var roleId) || roleId < 1 || roleId > 5) { System.Windows.MessageBox.Show("角色ID无效"); return; }

            var req = new UserManageDto
            {
                Username = tbUser.Text,
                Password = tbPwd.Password,
                DisplayName = tbName.Text,
                RoleId = roleId,
                IsActive = cbActive.IsChecked == true
            };
            await _api.PostAsync<UserManageDto>("api/users", req);
            StatusMessage = "创建成功";
            await Load();
        }
        catch (Exception ex)
        {
            StatusMessage = $"创建失败: {ex.Message}";
            System.Windows.MessageBox.Show("创建失败: " + ex.Message, "错误",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
    }
}

public class UserManageDto
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? Password { get; set; }
    public int RoleId { get; set; }
    public string? RoleName { get; set; }
    public bool IsActive { get; set; }
}
