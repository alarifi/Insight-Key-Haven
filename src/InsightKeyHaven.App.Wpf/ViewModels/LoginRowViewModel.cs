using System;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class LoginRowViewModel : ViewModelBase
{
    private readonly WebsiteLogin _login;
    private readonly ClipboardService _clipboard;
    private readonly VaultService _vaultService;

    public string Id => _login.Id;
    public string Label => _login.Label;
    public string Email => _login.Email ?? string.Empty;
    public string Username => _login.Username ?? string.Empty;
    public bool IsFavorite => _login.IsFavorite;

    private bool _isPasswordRevealed;
    public bool IsPasswordRevealed
    {
        get => _isPasswordRevealed;
        private set => SetProperty(ref _isPasswordRevealed, value);
    }

    private string? _passwordPlain;
    public string? PasswordPlain
    {
        get => _passwordPlain;
        private set => SetProperty(ref _passwordPlain, value);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "WPF data binding requires instance property")]
    public string PasswordMasked => "••••••••";

    public string TotpSecret => _login.TotpSecret ?? string.Empty;
    public bool HasTotp => !string.IsNullOrWhiteSpace(_login.TotpSecret);

    private string _totpCode = "------";
    public string TotpCode
    {
        get => _totpCode;
        private set => SetProperty(ref _totpCode, value);
    }

    private int _totpRemainingSeconds = 30;
    public int TotpRemainingSeconds
    {
        get => _totpRemainingSeconds;
        private set => SetProperty(ref _totpRemainingSeconds, value);
    }

    private System.Windows.Threading.DispatcherTimer? _totpTimer;

    public ICommand RevealPasswordCommand { get; }
    public ICommand HidePasswordCommand { get; }
    public ICommand CopyPasswordCommand { get; }
    public ICommand CopyUsernameCommand { get; }
    public ICommand CopyEmailCommand { get; }
    public ICommand CopyTotpCommand { get; }

    public LoginRowViewModel(WebsiteLogin login, ClipboardService clipboard, VaultService vaultService)
    {
        _login = login;
        _clipboard = clipboard;
        _vaultService = vaultService;

        RevealPasswordCommand = new RelayCommand(() =>
        {
            IsPasswordRevealed = true;
            PasswordPlain = _login.Password;
        });

        HidePasswordCommand = new RelayCommand(() =>
        {
            IsPasswordRevealed = false;
            PasswordPlain = null;
        });

        CopyPasswordCommand = new RelayCommand(() => _clipboard.CopySecure(_login.Password));
        CopyUsernameCommand = new RelayCommand(() => { if (!string.IsNullOrEmpty(Username)) _clipboard.CopySecure(Username); });
        CopyEmailCommand = new RelayCommand(() => { if (!string.IsNullOrEmpty(Email)) _clipboard.CopySecure(Email); });

        CopyTotpCommand = new RelayCommand(() =>
        {
            if (HasTotp && !string.IsNullOrEmpty(TotpCode) && TotpCode != "------")
            {
                _clipboard.CopySecure(TotpCode.Replace(" ", string.Empty));
            }
        });

        if (HasTotp)
        {
            RefreshTotp();
            _totpTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _totpTimer.Tick += (s, e) => RefreshTotp();
            _totpTimer.Start();
        }
    }

    public void RefreshTotp()
    {
        if (!HasTotp) return;
        try
        {
            TotpCode = InsightKeyHaven.Security.Cryptography.TotpService.GenerateCode(_login.TotpSecret);
            TotpRemainingSeconds = InsightKeyHaven.Security.Cryptography.TotpService.GetRemainingSeconds();
        }
        catch
        {
            TotpCode = "خطأ بالمفتاح";
        }
    }

    public override void ClearSensitiveData()
    {
        _totpTimer?.Stop();
        IsPasswordRevealed = false;
        PasswordPlain = null;
    }
}
