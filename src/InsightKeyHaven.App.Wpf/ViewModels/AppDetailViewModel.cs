using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class AppDetailViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;
    private readonly ClipboardService? _clipboard;
    private readonly Action? _navigateBack;

    public string? AppId { get; private set; }

    private string _name = string.Empty;
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    private string _vendor = string.Empty;
    public string Vendor { get => _vendor; set => SetProperty(ref _vendor, value); }
    private string _productCode = string.Empty;
    public string ProductCode { get => _productCode; set => SetProperty(ref _productCode, value); }
    private string _category = string.Empty;
    public string Category { get => _category; set => SetProperty(ref _category, value); }
    private string _downloadUrl = string.Empty;
    public string DownloadUrl { get => _downloadUrl; set => SetProperty(ref _downloadUrl, value); }
    private string _executablePath = string.Empty;
    public string ExecutablePath { get => _executablePath; set => SetProperty(ref _executablePath, value); }
    private string _installPath = string.Empty;
    public string InstallPath { get => _installPath; set => SetProperty(ref _installPath, value); }
    private string? _iconKey;
    public string? IconKey
    {
        get => _iconKey;
        set
        {
            if (SetProperty(ref _iconKey, value))
            {
                OnPropertyChanged(nameof(AppIconSource));
            }
        }
    }
    public ImageSource? AppIconSource
    {
        get
        {
            var resolved = LocalIconService.Default.ResolveIconFilePath(IconKey);
            if (!string.IsNullOrEmpty(resolved))
            {
                return LocalIconService.GetCachedImage(resolved, 64);
            }
            return LocalIconService.GetCachedImage(LocalIconService.GetVendorIconUri(Vendor), 64);
        }
    }
    private string _notes = string.Empty;
    public string Notes { get => _notes; set => SetProperty(ref _notes, value); }
    private string _tags = string.Empty;
    public string Tags { get => _tags; set => SetProperty(ref _tags, value); }
    private bool _isFavorite;
    public bool IsFavorite { get => _isFavorite; set => SetProperty(ref _isFavorite, value); }

    // Account Inline Form
    private bool _showAddAccountDialog;
    public bool ShowAddAccountDialog { get => _showAddAccountDialog; set => SetProperty(ref _showAddAccountDialog, value); }
    public string NewAccountLabel { get; set; } = "حساب مستخدم";
    public string NewAccountEmail { get; set; } = string.Empty;
    public string NewAccountUsername { get; set; } = string.Empty;
    public string NewAccountPassword { get; set; } = string.Empty;
    public string NewAccountNotes { get; set; } = string.Empty;
    public string NewAccountTotp { get; set; } = string.Empty;

    // License Inline Form
    private bool _showAddLicenseDialog;
    public bool ShowAddLicenseDialog { get => _showAddLicenseDialog; set => SetProperty(ref _showAddLicenseDialog, value); }
    public string NewLicenseType { get; set; } = "Retail";
    public string NewSerial { get; set; } = string.Empty;
    public string NewActivationCode { get; set; } = string.Empty;
    public string NewLicenseEmail { get; set; } = string.Empty;
    public EmailRequirement NewLicenseEmailReq { get; set; } = EmailRequirement.NotRequired;
    public string NewLicenseVersion { get; set; } = string.Empty;
    public string NewLicenseNotes { get; set; } = string.Empty;

    // Secret Inline Form
    private bool _showAddSecretDialog;
    public bool ShowAddSecretDialog { get => _showAddSecretDialog; set => SetProperty(ref _showAddSecretDialog, value); }
    public string NewSecretLabel { get; set; } = "سر إضافي";
    public string NewSecretType { get; set; } = "Secret";
    public string NewSecretValue { get; set; } = string.Empty;
    public string NewSecretNotes { get; set; } = string.Empty;

    public ObservableCollection<AppVersionRowViewModel> Versions { get; } = new();
    public ObservableCollection<AppAccountRowViewModel> Accounts { get; } = new();
    public ObservableCollection<LicenseRowViewModel> Licenses { get; } = new();
    public ObservableCollection<AppSecretRowViewModel> Secrets { get; } = new();

    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand BrowseExecutableCommand { get; }
    public ICommand TrashCommand { get; }
    public ICommand RestoreCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }

    public ICommand OpenAddAccountCommand { get; }
    public ICommand ConfirmAddAccountCommand { get; }
    public ICommand CancelAddAccountCommand { get; }
    public ICommand DeleteAccountCommand { get; }

    public ICommand OpenAddLicenseCommand { get; }
    public ICommand ConfirmAddLicenseCommand { get; }
    public ICommand CancelAddLicenseCommand { get; }
    public ICommand DeleteLicenseCommand { get; }

    public ICommand OpenAddSecretCommand { get; }
    public ICommand ConfirmAddSecretCommand { get; }
    public ICommand CancelAddSecretCommand { get; }
    public ICommand DeleteSecretCommand { get; }

    // Parameterless constructor for screenshot rendering
    public AppDetailViewModel()
    {
        SaveCommand = new RelayCommand(() => { });
        CancelCommand = new RelayCommand(() => { });
        BrowseExecutableCommand = new RelayCommand(() => { });
        TrashCommand = new RelayCommand(() => { });
        RestoreCommand = new RelayCommand(() => { });
        ToggleFavoriteCommand = new RelayCommand(() => { });
        OpenAddAccountCommand = new RelayCommand(() => { });
        ConfirmAddAccountCommand = new RelayCommand(() => { });
        CancelAddAccountCommand = new RelayCommand(() => { });
        DeleteAccountCommand = new RelayCommand(() => { });
        OpenAddLicenseCommand = new RelayCommand(() => { });
        ConfirmAddLicenseCommand = new RelayCommand(() => { });
        CancelAddLicenseCommand = new RelayCommand(() => { });
        DeleteLicenseCommand = new RelayCommand(() => { });
        OpenAddSecretCommand = new RelayCommand(() => { });
        ConfirmAddSecretCommand = new RelayCommand(() => { });
        CancelAddSecretCommand = new RelayCommand(() => { });
        DeleteSecretCommand = new RelayCommand(() => { });
    }

    public AppDetailViewModel(VaultService vaultService, ClipboardService clipboard, Action navigateBack)
    {
        _vaultService = vaultService;
        _clipboard = clipboard;
        _navigateBack = navigateBack;

        SaveCommand = new AsyncRelayCommand(SaveAsync);
        CancelCommand = new RelayCommand(() => _navigateBack?.Invoke());
        BrowseExecutableCommand = new AsyncRelayCommand(BrowseExecutableAsync);
        TrashCommand = new AsyncRelayCommand(TrashAsync);
        RestoreCommand = new AsyncRelayCommand(RestoreAsync);
        ToggleFavoriteCommand = new AsyncRelayCommand(ToggleFavoriteAsync);

        OpenAddAccountCommand = new RelayCommand(() => { ShowAddAccountDialog = true; });
        CancelAddAccountCommand = new RelayCommand(() => { ShowAddAccountDialog = false; });
        ConfirmAddAccountCommand = new AsyncRelayCommand(ConfirmAddAccountAsync);
        DeleteAccountCommand = new AsyncRelayCommand<AppAccountRowViewModel>(async (acc, ct) =>
        {
            if (acc != null && _vaultService != null && AppId != null)
            {
                await _vaultService.DeleteAppAccountAsync(acc.Id, ct);
                await LoadAsync(AppId);
            }
        });

        OpenAddLicenseCommand = new RelayCommand(() => { ShowAddLicenseDialog = true; });
        CancelAddLicenseCommand = new RelayCommand(() => { ShowAddLicenseDialog = false; });
        ConfirmAddLicenseCommand = new AsyncRelayCommand(ConfirmAddLicenseAsync);
        DeleteLicenseCommand = new AsyncRelayCommand<LicenseRowViewModel>(async (lic, ct) =>
        {
            if (lic != null && _vaultService != null && AppId != null)
            {
                await _vaultService.DeleteLicenseEntryAsync(lic.Id, ct);
                await LoadAsync(AppId);
            }
        });

        OpenAddSecretCommand = new RelayCommand(() => { ShowAddSecretDialog = true; });
        CancelAddSecretCommand = new RelayCommand(() => { ShowAddSecretDialog = false; });
        ConfirmAddSecretCommand = new AsyncRelayCommand(ConfirmAddSecretAsync);
        DeleteSecretCommand = new AsyncRelayCommand<AppSecretRowViewModel>(async (sec, ct) =>
        {
            if (sec != null && _vaultService != null && AppId != null)
            {
                await _vaultService.DeleteAppSecretAsync(sec.Id, ct);
                await LoadAsync(AppId);
            }
        });
    }

    public async Task LoadAsync(string appId)
    {
        if (_vaultService == null) return;
        AppId = appId;
        var app = await _vaultService.GetAppRecordAsync(appId);
        if (app != null)
        {
            Name = app.Name;
            Vendor = app.Vendor;
            ProductCode = app.ProductCode;
            Category = app.Category;
            DownloadUrl = app.DownloadUrl;
            ExecutablePath = app.ExecutablePath;
            InstallPath = app.InstallPath;
            IconKey = app.IconKey;
            Notes = app.Notes;
            Tags = string.Join(", ", app.Tags ?? Array.Empty<string>());
            IsFavorite = app.IsFavorite;

            Versions.Clear();
            var versions = await _vaultService.ListAppVersionsAsync(appId);
            foreach (var v in versions) Versions.Add(new AppVersionRowViewModel(v));

            Accounts.Clear();
            var accounts = await _vaultService.ListAppAccountsAsync(appId);
            int accIdx = 1;
            foreach (var a in accounts)
            {
                var row = new AppAccountRowViewModel(a, _clipboard!);
                row.RowIndex = accIdx++;
                Accounts.Add(row);
            }

            Licenses.Clear();
            var licenses = await _vaultService.ListLicenseEntriesAsync(appId);
            int licIdx = 1;
            foreach (var l in licenses)
            {
                var row = new LicenseRowViewModel(l, _clipboard!);
                row.RowIndex = licIdx++;
                Licenses.Add(row);
            }

            Secrets.Clear();
            var secrets = await _vaultService.ListAppSecretsAsync(appId);
            int secIdx = 1;
            foreach (var s in secrets)
            {
                var row = new AppSecretRowViewModel(s, _clipboard!);
                row.RowIndex = secIdx++;
                Secrets.Add(row);
            }
        }
    }

    private async Task EnsureAppSavedAsync()
    {
        if (string.IsNullOrWhiteSpace(AppId))
        {
            if (string.IsNullOrWhiteSpace(Name)) Name = "تطبيق جديد";
            var now = DateTimeOffset.UtcNow;
            AppId = Guid.NewGuid().ToString("N");
            var tags = Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var app = new AppRecord(
                AppId, Name, Vendor, ProductCode, Category,
                DownloadUrl, ExecutablePath, InstallPath, Notes,
                tags, IsFavorite, now, now, null, IconKey);
            await _vaultService!.SaveAppRecordAsync(app);
        }
    }

    private async Task ConfirmAddAccountAsync()
    {
        if (_vaultService == null) return;
        await EnsureAppSavedAsync();
        var now = DateTimeOffset.UtcNow;
        var acc = new AppAccount(
            Guid.NewGuid().ToString("N"),
            AppId!,
            string.IsNullOrWhiteSpace(NewAccountLabel) ? "حساب" : NewAccountLabel,
            NewAccountEmail,
            NewAccountUsername,
            NewAccountPassword,
            string.Empty,
            string.Empty,
            NewAccountNotes,
            now,
            now,
            NewAccountTotp);
        await _vaultService.SaveAppAccountAsync(acc);
        ShowAddAccountDialog = false;
        NewAccountEmail = string.Empty;
        NewAccountUsername = string.Empty;
        NewAccountPassword = string.Empty;
        NewAccountNotes = string.Empty;
        NewAccountTotp = string.Empty;
        await LoadAsync(AppId!);
    }

    private async Task ConfirmAddLicenseAsync()
    {
        if (_vaultService == null) return;
        await EnsureAppSavedAsync();
        var now = DateTimeOffset.UtcNow;
        var req = !string.IsNullOrWhiteSpace(NewLicenseEmail)
            ? (NewLicenseEmailReq == EmailRequirement.AnyEmail ? EmailRequirement.AnyEmail : EmailRequirement.Specific)
            : NewLicenseEmailReq;
        var lic = new LicenseEntry(
            Guid.NewGuid().ToString("N"),
            AppId!,
            NewSerial,
            NewActivationCode,
            string.IsNullOrWhiteSpace(NewLicenseType) ? "Retail" : NewLicenseType,
            LicenseStatus.Available,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            1,
            0,
            1,
            now,
            null,
            null,
            NewLicenseNotes,
            now,
            now,
            NewLicenseEmail,
            req,
            NewLicenseVersion,
            string.Empty);
        await _vaultService.SaveLicenseEntryAsync(lic);
        ShowAddLicenseDialog = false;
        NewSerial = string.Empty;
        NewActivationCode = string.Empty;
        NewLicenseEmail = string.Empty;
        NewLicenseVersion = string.Empty;
        NewLicenseNotes = string.Empty;
        await LoadAsync(AppId!);
    }

    private async Task ConfirmAddSecretAsync()
    {
        if (_vaultService == null) return;
        await EnsureAppSavedAsync();
        var now = DateTimeOffset.UtcNow;
        var sec = new AppSecret(
            Guid.NewGuid().ToString("N"),
            AppId!,
            string.IsNullOrWhiteSpace(NewSecretLabel) ? "سر إضافي" : NewSecretLabel,
            string.IsNullOrWhiteSpace(NewSecretType) ? "Secret" : NewSecretType,
            NewSecretValue,
            NewSecretNotes,
            now,
            now);
        await _vaultService.SaveAppSecretAsync(sec);
        ShowAddSecretDialog = false;
        NewSecretValue = string.Empty;
        NewSecretNotes = string.Empty;
        await LoadAsync(AppId!);
    }

    private async Task BrowseExecutableAsync(CancellationToken ct)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "اختيار الملف التنفيذي للبرنامج (.exe)",
            Filter = "البرامج التنفيذية (*.exe)|*.exe|جميع الملفات (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog() == true)
        {
            await ApplyExecutableInfoAsync(dlg.FileName, ct);
        }
    }

    public async Task ApplyExecutableInfoAsync(string exePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(exePath)) return;
        ExecutablePath = exePath;

        var (productName, companyName, installDir) = LocalIconService.ReadExeMetadata(exePath);
        if (!string.IsNullOrWhiteSpace(installDir)) InstallPath = installDir;
        if (string.IsNullOrWhiteSpace(Name) || Name == "تطبيق جديد") Name = productName;
        if (string.IsNullOrWhiteSpace(Vendor) && !string.IsNullOrWhiteSpace(companyName)) Vendor = companyName;

        var extractedKey = await LocalIconService.Default.ExtractAndSaveExeIconAsync(exePath, ct);
        if (!string.IsNullOrEmpty(extractedKey))
        {
            IconKey = extractedKey;
        }
    }

    private async Task SaveAsync()
    {
        if (_vaultService == null) return;
        if (string.IsNullOrWhiteSpace(Name)) return;
        var now = DateTimeOffset.UtcNow;
        var tags = Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var app = new AppRecord(
            AppId ?? Guid.NewGuid().ToString("N"),
            Name, Vendor, ProductCode, Category,
            DownloadUrl, ExecutablePath, InstallPath, Notes,
            tags, IsFavorite, now, now, null, IconKey);
        await _vaultService.SaveAppRecordAsync(app);
        _navigateBack?.Invoke();
    }

    private async Task TrashAsync()
    {
        if (_vaultService != null && AppId != null)
        {
            await _vaultService.SoftDeleteAsync(AppId);
            _navigateBack?.Invoke();
        }
    }

    private async Task RestoreAsync()
    {
        if (_vaultService != null && AppId != null)
            await _vaultService.RestoreFromTrashAsync(AppId);
    }

    private async Task ToggleFavoriteAsync()
    {
        if (_vaultService != null && AppId != null)
        {
            IsFavorite = !IsFavorite;
            await _vaultService.SetFavoriteAsync(AppId, IsFavorite);
        }
    }

    public override void ClearSensitiveData()
    {
        NewAccountPassword = string.Empty;
        NewAccountTotp = string.Empty;
        NewSerial = string.Empty;
        NewActivationCode = string.Empty;
        NewSecretValue = string.Empty;
        foreach (var acc in Accounts) acc.ClearSensitiveData();
        foreach (var lic in Licenses) lic.ClearSensitiveData();
        foreach (var sec in Secrets) sec.ClearSensitiveData();
    }
}

public class AppVersionRowViewModel : ViewModelBase
{
    public string Id { get; }
    public string Version { get; }
    public string Edition { get; }
    public string Architecture { get; }

    public AppVersionRowViewModel(AppVersion version)
    {
        Id = version.Id;
        Version = version.Version;
        Edition = version.Edition;
        Architecture = version.Architecture;
    }
}

public class AppAccountRowViewModel : ViewModelBase
{
    private readonly AppAccount _account;
    private readonly ClipboardService? _clipboard;

    public string Id => _account.Id;
    public string Label => _account.Label;
    public string Email => _account.Email;
    public string Username => _account.Username;
    public string AccountIdentifier => !string.IsNullOrWhiteSpace(_account.Email) ? _account.Email : _account.Username;
    public string Notes => _account.Notes ?? string.Empty;
    public string CustomerId => _account.CustomerId ?? string.Empty;
    public string TotpSecret => _account.TotpSecret ?? string.Empty;
    public bool HasTotp => !string.IsNullOrWhiteSpace(_account.TotpSecret);
    public string LastUsedDisplay => _account.UpdatedAt != default ? _account.UpdatedAt.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : "—";
    public int RowIndex { get; set; } = 1;

    private bool _isPasswordRevealed;
    public bool IsPasswordRevealed
    {
        get => _isPasswordRevealed;
        set
        {
            if (SetProperty(ref _isPasswordRevealed, value)) OnPropertyChanged(nameof(PasswordPlain));
        }
    }
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "WPF data binding requires instance property")]
    public string PasswordMasked => "••••••••";
    public string PasswordPlain => IsPasswordRevealed ? _account.Password : string.Empty;

    public ICommand RevealPasswordCommand { get; }
    public ICommand HidePasswordCommand { get; }
    public ICommand CopyPasswordCommand { get; }
    public ICommand CopyUsernameCommand { get; }
    public ICommand CopyEmailCommand { get; }
    public ICommand CopyTotpCommand { get; }
    public ICommand AutoTypeCommand { get; }

    public AppAccountRowViewModel(AppAccount account, ClipboardService? clipboard, string? executablePath = null)
    {
        _account = account;
        _clipboard = clipboard;
        RevealPasswordCommand = new RelayCommand(() => IsPasswordRevealed = true);
        HidePasswordCommand = new RelayCommand(() => IsPasswordRevealed = false);
        CopyPasswordCommand = new RelayCommand(() => _clipboard?.CopySecure(_account.Password));
        CopyUsernameCommand = new RelayCommand(() => _clipboard?.CopySecure(AccountIdentifier));
        CopyEmailCommand = new RelayCommand(() => _clipboard?.CopySecure(_account.Email));
        CopyTotpCommand = new RelayCommand(() => { if (!string.IsNullOrWhiteSpace(_account.TotpSecret)) _clipboard?.CopySecure(_account.TotpSecret); });
        AutoTypeCommand = new AsyncRelayCommand(async ct =>
        {
            if (!string.IsNullOrWhiteSpace(executablePath))
            {
                await DesktopAutoTypeService.FocusExeAndAutoTypeAsync(executablePath, AccountIdentifier, _account.Password);
            }
        });
    }

    public override void ClearSensitiveData() => IsPasswordRevealed = false;
}

public class LicenseRowViewModel : ViewModelBase
{
    private readonly LicenseEntry _entry;
    private readonly ClipboardService? _clipboard;

    public string Id => _entry.Id;
    public string LicenseType => _entry.LicenseType;
    public LicenseStatus Status => _entry.Status;
    public string AssignedDevice => _entry.AssignedDevice;
    public string AssignedUser => _entry.AssignedUser;
    public DateTimeOffset? ExpiryDate => _entry.ExpiryDate;
    public string RegisteredEmail => _entry.RegisteredEmail ?? string.Empty;
    public bool HasRegisteredEmail => !string.IsNullOrWhiteSpace(_entry.RegisteredEmail);
    public EmailRequirement EmailRequirement => _entry.EmailRequirement;
    public string Version => _entry.Version ?? string.Empty;
    public string Edition => _entry.Edition ?? string.Empty;
    public string Notes => _entry.Notes ?? string.Empty;
    public int RowIndex { get; set; } = 1;

    public string RegisteredEmailDisplay
    {
        get
        {
            if (_entry.EmailRequirement == EmailRequirement.AnyEmail) return "البريد: أي بريد";
            if (!string.IsNullOrWhiteSpace(_entry.RegisteredEmail)) return _entry.RegisteredEmail;
            return "غير مطلوب";
        }
    }

    public string StatusDisplay
    {
        get
        {
            return _entry.Status switch
            {
                LicenseStatus.Available => "متاح",
                LicenseStatus.Assigned => "مفعل",
                LicenseStatus.Used => "مستخدم",
                LicenseStatus.Expired => "منتهي",
                LicenseStatus.Revoked => "ملغى",
                _ => "متاح"
            };
        }
    }

    public bool IsActiveStatus => _entry.Status == LicenseStatus.Assigned || _entry.Status == LicenseStatus.Available;

    private bool _isSerialRevealed;
    public bool IsSerialRevealed
    {
        get => _isSerialRevealed;
        set
        {
            if (SetProperty(ref _isSerialRevealed, value)) OnPropertyChanged(nameof(SerialPlain));
        }
    }
    
    public string SerialMasked
    {
        get
        {
            var s = _entry.Serial;
            if (string.IsNullOrWhiteSpace(s)) return "—";
            if (s.Length <= 8) return "••••••••";
            return $"{s[..4]} •••••••••• {s[^4..]}";
        }
    }

    public string SerialPlain => IsSerialRevealed ? _entry.Serial : string.Empty;

    private bool _isActivationCodeRevealed;
    public bool IsActivationCodeRevealed
    {
        get => _isActivationCodeRevealed;
        set
        {
            if (SetProperty(ref _isActivationCodeRevealed, value)) OnPropertyChanged(nameof(ActivationCodePlain));
        }
    }
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "WPF data binding requires instance property")]
    public string ActivationCodeMasked => "••••••••••••••••";
    public string ActivationCodePlain => IsActivationCodeRevealed ? _entry.ActivationCode : string.Empty;

    public ICommand RevealSerialCommand { get; }
    public ICommand HideSerialCommand { get; }
    public ICommand CopySerialCommand { get; }
    public ICommand RevealActivationCodeCommand { get; }
    public ICommand HideActivationCodeCommand { get; }
    public ICommand CopyActivationCodeCommand { get; }
    public ICommand CopyEmailCommand { get; }

    public LicenseRowViewModel(LicenseEntry entry, ClipboardService? clipboard)
    {
        _entry = entry;
        _clipboard = clipboard;
        RevealSerialCommand = new RelayCommand(() => IsSerialRevealed = true);
        HideSerialCommand = new RelayCommand(() => IsSerialRevealed = false);
        CopySerialCommand = new RelayCommand(() => _clipboard?.CopySecure(_entry.Serial));
        RevealActivationCodeCommand = new RelayCommand(() => IsActivationCodeRevealed = true);
        HideActivationCodeCommand = new RelayCommand(() => IsActivationCodeRevealed = false);
        CopyActivationCodeCommand = new RelayCommand(() => _clipboard?.CopySecure(_entry.ActivationCode));
        CopyEmailCommand = new RelayCommand(() => { if (!string.IsNullOrWhiteSpace(_entry.RegisteredEmail)) _clipboard?.CopySecure(_entry.RegisteredEmail); });
    }

    public override void ClearSensitiveData()
    {
        IsSerialRevealed = false;
        IsActivationCodeRevealed = false;
    }
}

public class AppSecretRowViewModel : ViewModelBase
{
    private readonly AppSecret _secret;
    private readonly ClipboardService? _clipboard;

    public string Id => _secret.Id;
    public string ApplicationId => _secret.ApplicationId;
    public string Label => _secret.Label;
    public string SecretType => _secret.SecretType;
    public string Notes => _secret.Notes;
    public int RowIndex { get; set; } = 1;

    private bool _isSecretRevealed;
    public bool IsSecretRevealed
    {
        get => _isSecretRevealed;
        set
        {
            if (SetProperty(ref _isSecretRevealed, value)) OnPropertyChanged(nameof(SecretPlain));
        }
    }
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "WPF data binding requires instance property")]
    public string SecretMasked => "••••••••••••••••";
    public string SecretPlain => IsSecretRevealed ? _secret.SecretValue : string.Empty;

    public ICommand RevealSecretCommand { get; }
    public ICommand HideSecretCommand { get; }
    public ICommand CopySecretCommand { get; }

    public AppSecretRowViewModel(AppSecret secret, ClipboardService? clipboard)
    {
        _secret = secret;
        _clipboard = clipboard;
        RevealSecretCommand = new RelayCommand(() => IsSecretRevealed = true);
        HideSecretCommand = new RelayCommand(() => IsSecretRevealed = false);
        CopySecretCommand = new RelayCommand(() => _clipboard?.CopySecure(_secret.SecretValue));
    }

    public override void ClearSensitiveData() => IsSecretRevealed = false;
}
