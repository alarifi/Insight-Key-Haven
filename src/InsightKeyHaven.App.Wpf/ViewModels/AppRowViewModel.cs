using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class AppRowViewModel : ViewModelBase
{
    private readonly AppRecord _app;

    public string Id => _app.Id;
    public string Name => _app.Name;
    public string Vendor => _app.Vendor ?? string.Empty;
    public string Category => _app.Category ?? string.Empty;
    public string ExecutablePath => _app.ExecutablePath ?? string.Empty;
    public string ExecutableName => !string.IsNullOrWhiteSpace(ExecutablePath) ? Path.GetFileName(ExecutablePath) : string.Empty;
    public bool HasExecutable => !string.IsNullOrWhiteSpace(ExecutablePath);
    public bool IsFavorite => _app.IsFavorite;
    public int VersionCount { get; }

    public ObservableCollection<AppAccountRowViewModel> Accounts { get; } = new();
    public ObservableCollection<LicenseRowViewModel> Licenses { get; } = new();
    public ObservableCollection<AppSecretRowViewModel> Secrets { get; } = new();

    public int AccountCount => Accounts.Count;
    public int LicenseCount => Licenses.Count;
    public int SecretCount => Secrets.Count;
    public bool HasAccounts => Accounts.Count > 0;
    public bool HasLicenses => Licenses.Count > 0;
    public bool HasSecrets => Secrets.Count > 0;
    public bool IsLicenseOnlyApp => LicenseCount > 0 && AccountCount == 0 && SecretCount == 0 && !HasExecutable;

    private bool _isExpanded;
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public string DisplayName => Name;
    public string Description => !string.IsNullOrEmpty(Vendor) ? (!string.IsNullOrEmpty(Category) ? $"{Vendor} • {Category}" : Vendor) : Category;
    public string VendorIconUri => LocalIconService.GetVendorIconUri(Vendor);
    public ImageSource? AppIconSource
    {
        get
        {
            var resolved = LocalIconService.Default.ResolveIconFilePath(_app.IconKey);
            if (!string.IsNullOrEmpty(resolved))
            {
                return LocalIconService.GetCachedImage(resolved, 48);
            }
            return LocalIconService.GetCachedImage(VendorIconUri, 48);
        }
    }

    public ICommand ToggleExpandCommand { get; }
    public ICommand EditAppCommand { get; }
    public ICommand DeleteAppCommand { get; }
    public ICommand AddAccountCommand { get; }
    public ICommand AddLicenseCommand { get; }
    public ICommand DeleteAccountCommand { get; }
    public ICommand DeleteLicenseCommand { get; }
    public ICommand DeleteSecretCommand { get; }

    public AppRowViewModel(AppRecord app, int versionCount)
        : this(app, versionCount, null, null, null, null, null, null, null, null, null, null)
    {
    }

    public AppRowViewModel(
        AppRecord app,
        int versionCount,
        IEnumerable<AppAccountRowViewModel>? accounts,
        IEnumerable<LicenseRowViewModel>? licenses,
        IEnumerable<AppSecretRowViewModel>? secrets,
        Action<string?>? navigateToDetail = null,
        Func<string, Task>? deleteApp = null,
        Action<string>? onAddAccount = null,
        Action<string>? onAddLicense = null,
        Func<string, Task>? deleteAccount = null,
        Func<string, Task>? deleteLicense = null,
        Func<string, Task>? deleteSecret = null)
    {
        _app = app ?? throw new ArgumentNullException(nameof(app));
        VersionCount = versionCount;

        if (accounts != null)
        {
            foreach (var a in accounts) Accounts.Add(a);
        }

        if (licenses != null)
        {
            foreach (var l in licenses) Licenses.Add(l);
        }

        if (secrets != null)
        {
            foreach (var s in secrets) Secrets.Add(s);
        }

        ToggleExpandCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
        EditAppCommand = new RelayCommand(() => navigateToDetail?.Invoke(Id));
        DeleteAppCommand = new AsyncRelayCommand(async (ct) =>
        {
            if (deleteApp != null) await deleteApp(Id);
        });

        AddAccountCommand = new RelayCommand(() => onAddAccount?.Invoke(Id));
        AddLicenseCommand = new RelayCommand(() => onAddLicense?.Invoke(Id));

        DeleteAccountCommand = new AsyncRelayCommand<AppAccountRowViewModel>(async (acc, ct) =>
        {
            if (acc != null && deleteAccount != null)
            {
                await deleteAccount(acc.Id);
                Accounts.Remove(acc);
                OnPropertyChanged(nameof(AccountCount));
                OnPropertyChanged(nameof(HasAccounts));
            }
        });

        DeleteLicenseCommand = new AsyncRelayCommand<LicenseRowViewModel>(async (lic, ct) =>
        {
            if (lic != null && deleteLicense != null)
            {
                await deleteLicense(lic.Id);
                Licenses.Remove(lic);
                OnPropertyChanged(nameof(LicenseCount));
                OnPropertyChanged(nameof(HasLicenses));
            }
        });

        DeleteSecretCommand = new AsyncRelayCommand<AppSecretRowViewModel>(async (sec, ct) =>
        {
            if (sec != null && deleteSecret != null)
            {
                await deleteSecret(sec.Id);
                Secrets.Remove(sec);
                OnPropertyChanged(nameof(SecretCount));
                OnPropertyChanged(nameof(HasSecrets));
            }
        });
    }

    public override void ClearSensitiveData()
    {
        foreach (var acc in Accounts) acc.ClearSensitiveData();
        foreach (var lic in Licenses) lic.ClearSensitiveData();
        foreach (var sec in Secrets) sec.ClearSensitiveData();
    }
}
