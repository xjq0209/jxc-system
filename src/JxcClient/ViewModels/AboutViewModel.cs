using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using JxcClient.Services;

namespace JxcClient.ViewModels;

public partial class AboutViewModel : ObservableObject
{
    [ObservableProperty] private string _version = "1.5";
    [ObservableProperty] private string _clientVersion = "1.5";
    [ObservableProperty] private string _apiVersion = "1.5";
    [ObservableProperty] private string _architecture = Environment.Is64BitProcess ? "x64" : "x86";
    [ObservableProperty] private string _copyright = "© 2026 进销存管理系统";
    [ObservableProperty] private string _footer = "进销存管理系统 — 中小企业进销存解决方案";

    [ObservableProperty] private string _licenseStatus = "";
    [ObservableProperty] private string _licenseMessage = "";

    [ObservableProperty] private bool _isActivationOpen;
    [ObservableProperty] private string _machineCode = "";
    [ObservableProperty] private string _activationCodeInput = "";
    [ObservableProperty] private string _activationMessage = "";

    public AboutViewModel()
    {
        _machineCode = MachineId.Get();
        RefreshLicenseStatus();
    }

    public void RefreshLicenseStatus()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        if (ActivationService.IsActivated(baseDir))
        {
            LicenseStatus = "✓ 已激活";
            LicenseMessage = "本软件已激活，感谢您的支持。";
        }
        else
        {
            LicenseStatus = "⚠ 未激活";
            LicenseMessage = "请点击下方按钮激活软件。";
        }
    }

    [RelayCommand]
    private void OpenActivation()
    {
        MachineCode = MachineId.Get();
        ActivationCodeInput = "";
        ActivationMessage = "";
        IsActivationOpen = true;
    }

    [RelayCommand]
    private void CloseActivation() => IsActivationOpen = false;

    [RelayCommand]
    private void CopyMachineCode()
    {
        try { System.Windows.Clipboard.SetText(MachineCode); ActivationMessage = "✓ 已复制到剪贴板"; }
        catch { ActivationMessage = "复制失败，请手动选中"; }
    }

    [RelayCommand]
    private void Activate()
    {
        if (string.IsNullOrWhiteSpace(ActivationCodeInput)) { ActivationMessage = "请输入激活码"; return; }
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        if (ActivationService.Activate(baseDir, ActivationCodeInput.Trim()))
        {
            ActivationMessage = "✓ 激活成功！";
            RefreshLicenseStatus();
            _ = Task.Run(async () => { await Task.Delay(1500); System.Windows.Application.Current.Dispatcher.Invoke(CloseActivation); });
        }
        else ActivationMessage = "❌ 激活码无效";
    }
}
