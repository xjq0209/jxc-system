using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    private readonly ApiClient _api;

    [ObservableProperty] private string _username = "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _errorMessage = "";
    [ObservableProperty] private bool _isLoading;

    public event Action? LoginSucceeded;

    public bool IsLoggedIn { get; private set; }
    public string? CurrentRole => ApiClient.CurrentRole;

    public LoginViewModel(ApiClient api) { _api = api; }

    [RelayCommand]
    private async Task Login()
    {
        ErrorMessage = "";
        IsLoading = true;
        try
        {
            var result = await _api.PostAsync<LoginResult>("api/auth/login",
                new { Username, Password });
            if (result != null)
            {
                _api.SetToken(result.Token);
                ApiClient.CurrentRole = result.Role;
                IsLoggedIn = true;
                LoginSucceeded?.Invoke();
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = "登录失败: " + ex.Message;
        }
        finally { IsLoading = false; }
    }

    private class LoginResult
    {
        public string Token { get; set; } = "";
        public string Role { get; set; } = "";
    }
}
