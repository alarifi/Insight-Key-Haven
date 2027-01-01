using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Security.Cryptography;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly UserSettingsService? _settingsService;
    private readonly VaultCoordinator? _coordinator;
    private readonly AppPaths? _paths;
    public Action? OpenBackupCenter { get; set; }

    // Active Section Tab (0: Security, 1: System, 2: Storage, 3: Appearance, 4: About)
    private int _selectedTabIndex;
    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set => SetProperty(ref _selectedTabIndex, value);
    }

    // --- Security & Auto-Lock ---
    private int _selectedAutoLockIndex = 3; // 15 mins default
    public int SelectedAutoLockIndex
    {
        get => _selectedAutoLockIndex;
        set
        {
            if (SetProperty(ref _selectedAutoLockIndex, value))
            {
                SaveUserSettings();
            }
        }
    }

    private bool _lockOnWindowsLock = true;
    public bool LockOnWindowsLock
    {
        get => _lockOnWindowsLock;
        set
        {
            if (SetProperty(ref _lockOnWindowsLock, value))
            {
                SaveUserSettings();
            }
        }
    }

    private int _selectedClipboardIndex = 1; // 30s default
    public int SelectedClipboardIndex
    {
        get => _selectedClipboardIndex;
        set
        {
            if (SetProperty(ref _selectedClipboardIndex, value))
            {
                SaveUserSettings();
            }
        }
    }

    // Master Password Change
    private string _currentPassword = string.Empty;
    public string CurrentPassword
    {
        get => _currentPassword;
        set => SetProperty(ref _currentPassword, value);
    }

    private string _newPassword = string.Empty;
    public string NewPassword
    {
        get => _newPassword;
        set => SetProperty(ref _newPassword, value);
    }

    private string _confirmNewPassword = string.Empty;
    public string ConfirmNewPassword
    {
        get => _confirmNewPassword;
        set => SetProperty(ref _confirmNewPassword, value);
    }

    private string _passwordChangeStatus = string.Empty;
    public string PasswordChangeStatus
    {
        get => _passwordChangeStatus;
        private set => SetProperty(ref _passwordChangeStatus, value);
    }

    private bool _isPasswordChangeSuccess;
    public bool IsPasswordChangeSuccess
    {
        get => _isPasswordChangeSuccess;
        private set => SetProperty(ref _isPasswordChangeSuccess, value);
    }

    private bool _isPasswordChanging;
    public bool IsPasswordChanging
    {
        get => _isPasswordChanging;
        private set => SetProperty(ref _isPasswordChanging, value);
    }

    // Emergency Kit Status
    private string _emergencyKitStatus = string.Empty;
    public string EmergencyKitStatus
    {
        get => _emergencyKitStatus;
        private set => SetProperty(ref _emergencyKitStatus, value);
    }

    // --- System & Tray Integration ---
    private bool _startWithWindows;
    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (SetProperty(ref _startWithWindows, value))
            {
                SaveUserSettings();
            }
        }
    }

    private bool _minimizeToTrayOnClose = true;
    public bool MinimizeToTrayOnClose
    {
        get => _minimizeToTrayOnClose;
        set
        {
            if (SetProperty(ref _minimizeToTrayOnClose, value))
            {
                SaveUserSettings();
            }
        }
    }

#pragma warning disable CA1822
    public string GlobalHotkeyText => LocalizationService.T(
        "Ctrl + Alt + K (Launch Quick Search from anywhere)",
        "Ctrl + Alt + K (تشغيل نافذة البحث السريع من أي مكان)");
#pragma warning restore CA1822

    // --- Storage & Backup ---
    public string VaultDatabasePath => _paths?.DatabasePath ?? @"%LocalAppData%\InsightKeyHaven\vault\vault.db";
    public string BackupDirectoryPath => _paths?.BackupDirectory ?? @"%LocalAppData%\InsightKeyHaven\backups";

    private bool _autoBackupOnExit = true;
    public bool AutoBackupOnExit
    {
        get => _autoBackupOnExit;
        set
        {
            if (SetProperty(ref _autoBackupOnExit, value))
            {
                SaveUserSettings();
            }
        }
    }

    private string _backupStatusMessage = string.Empty;
    public string BackupStatusMessage
    {
        get => _backupStatusMessage;
        private set => SetProperty(ref _backupStatusMessage, value);
    }

    // --- About & Commercial License ---
    private readonly LicenseManagerService _licenseManager = LicenseManagerService.Default;
    public bool IsNotPro => !_licenseManager.IsPro;
#pragma warning disable CA1822
    public string AppTitle => LocalizationService.T("Insight KeyHaven", "بيت الأسرار — Insight KeyHaven");
    public string AppVersion => LocalizationService.T("v0.8.1 (Release Build)", "الإصدار v0.8.1 (نسخة رسمية)");
    public string DeveloperInfo => LocalizationService.T(
        "Insight Software — 100% Offline Zero-Cloud Encryption",
        "Insight Software — تشفير محلي 100% بدون سحابة");
#pragma warning restore CA1822
    public string LicenseType => _licenseManager.IsPro
        ? LocalizationService.T("Pro Enterprise License (Activated)", "ترخيص Pro الاحترافي (مفعل)")
        : LocalizationService.T("Trial Edition (Limited Capacity)", "النسخة التجريبية (سعة محدودة)");
    public string EditionText => _licenseManager.GetStatusSummary(LocalizationService.IsArabic);

    private int _selectedThemeIndex;
    public int SelectedThemeIndex
    {
        get => _selectedThemeIndex;
        set
        {
            if (SetProperty(ref _selectedThemeIndex, value))
            {
                string theme = value == 1 ? "Light" : "Dark";
                ThemeService.ApplyTheme(theme);
                SaveUserSettings();
            }
        }
    }

    private int _selectedLanguageIndex;
    public int SelectedLanguageIndex
    {
        get => _selectedLanguageIndex;
        set
        {
            if (SetProperty(ref _selectedLanguageIndex, value))
            {
                string lang = value == 1 ? "ar" : "en";
                LocalizationService.ApplyLanguage(lang);
                SaveUserSettings();
                OnPropertyChanged(nameof(AppTitle));
                OnPropertyChanged(nameof(AppVersion));
                OnPropertyChanged(nameof(LicenseType));
                OnPropertyChanged(nameof(EditionText));
                OnPropertyChanged(nameof(DeveloperInfo));
                OnPropertyChanged(nameof(IsNotPro));
            }
        }
    }

    private string _updateStatusMessage = string.Empty;
    public string UpdateStatusMessage
    {
        get => _updateStatusMessage;
        private set => SetProperty(ref _updateStatusMessage, value);
    }

    private string _licenseSerialInput = string.Empty;
    public string LicenseSerialInput
    {
        get => _licenseSerialInput;
        set => SetProperty(ref _licenseSerialInput, value);
    }

    private string _licenseActivationStatus = string.Empty;
    public string LicenseActivationStatus
    {
        get => _licenseActivationStatus;
        private set => SetProperty(ref _licenseActivationStatus, value);
    }

    private readonly BrowserExtensionService? _extensionService;

    // --- Browser Extension Integration ---
    private string _browserExtensionStatus = string.Empty;
    public string BrowserExtensionStatus
    {
        get => _browserExtensionStatus;
        private set => SetProperty(ref _browserExtensionStatus, value);
    }

    private bool _isBrowserExtensionSuccess;
    public bool IsBrowserExtensionSuccess
    {
        get => _isBrowserExtensionSuccess;
        private set => SetProperty(ref _isBrowserExtensionSuccess, value);
    }

    // Commands
    public ICommand ChangePasswordCommand { get; }
    public ICommand GenerateEmergencyKitCommand { get; }
    public ICommand OpenVaultFolderCommand { get; }
    public ICommand OpenBackupFolderCommand { get; }
    public ICommand CreateInstantBackupCommand { get; }
    public ICommand CheckForUpdatesCommand { get; }
    public ICommand OpenUserGuideCommand { get; }
    public ICommand ActivateLicenseCommand { get; }
    public ICommand StartTrialCommand { get; }
    public ICommand RegisterBrowserExtensionCommand { get; }
    public ICommand OpenExtensionFolderCommand { get; }

    // Designer and screenshot parameterless constructor
    public SettingsViewModel() : this(null, null, null, null, null)
    {
    }

    public SettingsViewModel(
        UserSettingsService? settingsService,
        VaultCoordinator? coordinator,
        AppPaths? paths,
        VaultBackupService? backupService,
        BrowserExtensionService? extensionService = null)
    {
        _settingsService = settingsService;
        _coordinator = coordinator;
        _paths = paths;
        _ = backupService;
        _extensionService = extensionService;

        // Load existing settings
        LoadUserSettings();

        ChangePasswordCommand = new AsyncRelayCommand(ExecuteChangePasswordAsync);
        GenerateEmergencyKitCommand = new AsyncRelayCommand(ExecuteGenerateEmergencyKitAsync);
        OpenVaultFolderCommand = new RelayCommand(ExecuteOpenVaultFolder);
        OpenBackupFolderCommand = new RelayCommand(ExecuteOpenBackupFolder);
        CreateInstantBackupCommand = new AsyncRelayCommand(ExecuteCreateInstantBackupAsync);
        CheckForUpdatesCommand = new AsyncRelayCommand(ExecuteCheckForUpdatesAsync);
        OpenUserGuideCommand = new RelayCommand(ExecuteOpenUserGuide);
        ActivateLicenseCommand = new AsyncRelayCommand(async ct =>
        {
            if (string.IsNullOrWhiteSpace(LicenseSerialInput))
            {
                LicenseActivationStatus = LocalizationService.T("Please enter a license key first.", "يرجى إدخال مفتاح الترخيص أولاً.");
                return;
            }
            var res = await LicenseManagerService.Default.ActivateProAsync(LicenseSerialInput.Trim(), ct);
            LicenseActivationStatus = res.Success ? $"✔ {res.Message}" : $"⚠ {res.Message}";
            OnPropertyChanged(nameof(LicenseType));
            OnPropertyChanged(nameof(EditionText));
            OnPropertyChanged(nameof(IsNotPro));
        });
        StartTrialCommand = new AsyncRelayCommand(async ct =>
        {
            var res = await LicenseManagerService.Default.StartOnlineTrialAsync(null, ct);
            LicenseActivationStatus = res.Success ? $"✔ {res.Message}" : $"ℹ {res.Message}";
            OnPropertyChanged(nameof(LicenseType));
            OnPropertyChanged(nameof(EditionText));
            OnPropertyChanged(nameof(IsNotPro));
        });
        RegisterBrowserExtensionCommand = new RelayCommand(ExecuteRegisterBrowserExtension);
        OpenExtensionFolderCommand = new RelayCommand(ExecuteOpenExtensionFolder);
    }

    private void LoadUserSettings()
    {
        if (_settingsService == null) return;
        var s = _settingsService.Current;

        _selectedAutoLockIndex = s.AutoLockMinutes switch
        {
            0 => 0,
            1 => 1,
            5 => 2,
            15 => 3,
            30 => 4,
            60 => 5,
            _ => 3
        };

        _lockOnWindowsLock = s.LockOnWindowsLock;

        _selectedClipboardIndex = s.ClipboardClearSeconds switch
        {
            15 => 0,
            30 => 1,
            60 => 2,
            120 => 3,
            _ => 1
        };

        _startWithWindows = s.StartWithWindows;
        _minimizeToTrayOnClose = s.MinimizeToTrayOnClose;
        _autoBackupOnExit = false; // Automatic exit backup is unavailable in this release.
        _selectedThemeIndex = string.Equals(s.Theme, "Light", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        _selectedLanguageIndex = string.Equals(s.Language, "ar", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
    }

    private void SaveUserSettings()
    {
        if (_settingsService == null) return;

        var autoLockMinutes = SelectedAutoLockIndex switch
        {
            0 => 0,
            1 => 1,
            2 => 5,
            3 => 15,
            4 => 30,
            5 => 60,
            _ => 15
        };

        var clipboardSeconds = SelectedClipboardIndex switch
        {
            0 => 15,
            1 => 30,
            2 => 60,
            3 => 120,
            _ => 30
        };

        var s = new UserSettings
        {
            AutoLockMinutes = autoLockMinutes,
            LockOnWindowsLock = LockOnWindowsLock,
            ClipboardClearSeconds = clipboardSeconds,
            StartWithWindows = StartWithWindows,
            MinimizeToTrayOnClose = MinimizeToTrayOnClose,
            GlobalHotkey = "Ctrl+Alt+K",
            Theme = SelectedThemeIndex == 1 ? "Light" : "Dark",
            UiScale = "100%",
            AutoBackupOnExit = AutoBackupOnExit,
            Language = SelectedLanguageIndex == 1 ? "ar" : "en"
        };

        _settingsService.SaveSettings(s);
    }

    private async Task ExecuteChangePasswordAsync()
    {
        if (IsPasswordChanging) return;

        if (string.IsNullOrEmpty(CurrentPassword))
        {
            PasswordChangeStatus = "يرجى إدخال كلمة المرور الحالية أولاً.";
            IsPasswordChangeSuccess = false;
            return;
        }

        if (string.IsNullOrEmpty(NewPassword) || NewPassword.Length < 12)
        {
            PasswordChangeStatus = "يجب ألا تقل كلمة المرور الجديدة عن 12 محرفاً للأمان.";
            IsPasswordChangeSuccess = false;
            return;
        }

        if (NewPassword != ConfirmNewPassword)
        {
            PasswordChangeStatus = "كلمة المرور الجديدة غير متطابقة مع تأكيد كلمة المرور.";
            IsPasswordChangeSuccess = false;
            return;
        }

        if (_coordinator == null) return;

        IsPasswordChanging = true;
        PasswordChangeStatus = "جارٍ تشفير وإعادة اشتقاق مفاتيح الخزنة بأمان...";

        try
        {
            var oldBytes = Encoding.UTF8.GetBytes(CurrentPassword);
            var newBytes = Encoding.UTF8.GetBytes(NewPassword);

            var success = await _coordinator.ChangeMasterPasswordAsync(oldBytes, newBytes);

            Array.Clear(oldBytes, 0, oldBytes.Length);
            Array.Clear(newBytes, 0, newBytes.Length);

            if (success)
            {
                PasswordChangeStatus = "✔ تم تغيير كلمة المرور الرئيسية بنجاح! الخزنة محمية بالمفتاح الجديد.";
                IsPasswordChangeSuccess = true;
                CurrentPassword = string.Empty;
                NewPassword = string.Empty;
                ConfirmNewPassword = string.Empty;
            }
            else
            {
                PasswordChangeStatus = "✖ فشل التغيير: كلمة المرور الحالية غير صحيحة.";
                IsPasswordChangeSuccess = false;
            }
        }
        catch (Exception ex)
        {
            PasswordChangeStatus = $"خطأ أثناء التغيير: {ex.Message}";
            IsPasswordChangeSuccess = false;
        }
        finally
        {
            IsPasswordChanging = false;
        }
    }

    private async Task ExecuteGenerateEmergencyKitAsync()
    {
        if (_paths == null) return;

        try
        {
            var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var fileName = $"Insight_KeyHaven_Emergency_Kit_{DateTime.Now:yyyyMMdd_HHmmss}.html";
            var destPath = Path.Combine(desktopPath, fileName);

            var path = await EmergencyKitService.GenerateEmergencyKitHtmlAsync(destPath, _paths.VaultDirectory);
            EmergencyKitStatus = $"✔ تم إنشاء وثيقة الطوارئ وحفظها على سطح المكتب بنجاح: {fileName}";
        }
        catch (Exception ex)
        {
            EmergencyKitStatus = $"فشل إنشاء وثيقة الطوارئ: {ex.Message}";
        }
    }

    private void ExecuteOpenVaultFolder()
    {
        if (_paths != null && Directory.Exists(_paths.VaultDirectory))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _paths.VaultDirectory,
                UseShellExecute = true
            });
        }
    }

    private void ExecuteOpenBackupFolder()
    {
        if (_paths != null && Directory.Exists(_paths.BackupDirectory))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _paths.BackupDirectory,
                UseShellExecute = true
            });
        }
    }

    private Task ExecuteCreateInstantBackupAsync()
    {
        // Reuse the supported password-protected backup workflow instead of making
        // a key-protected file that the restore UI cannot open.
        if (OpenBackupCenter != null) OpenBackupCenter();
        else BackupStatusMessage = "افتح مركز النسخ الاحتياطي لاختيار كلمة مرور النسخة ومسار حفظها.";
        return Task.CompletedTask;
    }

    private async Task ExecuteCheckForUpdatesAsync()
    {
        UpdateStatusMessage = "جاري التحقق من التحديثات من GitHub / Insight Software...";
        var res = await UpdateCheckService.CheckForUpdatesAsync();
        UpdateStatusMessage = res.Message;
        if (res.UpdateAvailable && !string.IsNullOrWhiteSpace(res.ReleaseUrl))
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = res.ReleaseUrl, UseShellExecute = true });
            }
            catch { }
        }
    }

    private void ExecuteRegisterBrowserExtension()
    {
        try
        {
            var svc = _extensionService ?? new BrowserExtensionService(_paths ?? new AppPaths());
            svc.RegisterHost();
            BrowserExtensionStatus = "✔ تم تسجيل وتفعيل إضافة المتصفح بنجاح لـ Chrome و Edge و Brave!";
            IsBrowserExtensionSuccess = true;
        }
        catch (Exception ex)
        {
            BrowserExtensionStatus = $"فشل التسجيل: {ex.Message}";
            IsBrowserExtensionSuccess = false;
        }
    }

    private void ExecuteOpenExtensionFolder()
    {
        try
        {
            var baseDir = AppContext.BaseDirectory;
            var extPath = Path.Combine(baseDir, "..", "..", "..", "src", "InsightKeyHaven.BrowserExtension");
            if (!Directory.Exists(extPath))
            {
                extPath = Path.Combine(baseDir, "BrowserExtension");
            }
            if (Directory.Exists(extPath))
            {
                Process.Start(new ProcessStartInfo { FileName = Path.GetFullPath(extPath), UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            BrowserExtensionStatus = $"تعذر فتح المجلد: {ex.Message}";
        }
    }

    private void ExecuteOpenUserGuide()
    {
        try
        {
            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "docs", "InsightKeyHaven_User_Guide_EN.pdf"),
                Path.Combine(AppContext.BaseDirectory, "InsightKeyHaven_User_Guide_EN.pdf"),
                Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "docs", "InsightKeyHaven_User_Guide_EN.pdf"))
            };
            var found = candidates.FirstOrDefault(File.Exists);
            if (found != null)
            {
                Process.Start(new ProcessStartInfo { FileName = found, UseShellExecute = true });
                UpdateStatusMessage = "✔ تم فتح دليل المستخدم (PDF).";
            }
            else
            {
                UpdateStatusMessage = "⚠ ملف دليل المستخدم غير موجود في مجلد البرنامج.";
            }
        }
        catch (Exception ex)
        {
            UpdateStatusMessage = $"تعذر فتح دليل المستخدم: {ex.Message}";
        }
    }

    public override void ClearSensitiveData()
    {
        CurrentPassword = string.Empty;
        NewPassword = string.Empty;
        ConfirmNewPassword = string.Empty;
    }
}
