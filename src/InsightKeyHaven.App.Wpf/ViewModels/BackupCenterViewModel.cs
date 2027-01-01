using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Security;
using InsightKeyHaven.Security.Cryptography;
using Microsoft.Win32;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class BackupCenterViewModel : ViewModelBase
{
    private readonly VaultBackupService? _backupService;
    private readonly AppPaths? _appPaths;
    private readonly Action? _onRestoreSucceeded;
    private readonly VaultService? _vaultService;

    private string _backupDestinationPath = string.Empty;
    public string BackupDestinationPath
    {
        get => _backupDestinationPath;
        set => SetProperty(ref _backupDestinationPath, value);
    }

    private string _backupPassword = string.Empty;
    public string BackupPassword
    {
        get => _backupPassword;
        set => SetProperty(ref _backupPassword, value);
    }

    private string _backupPasswordConfirm = string.Empty;
    public string BackupPasswordConfirm
    {
        get => _backupPasswordConfirm;
        set => SetProperty(ref _backupPasswordConfirm, value);
    }

    private string _backupStatusMessage = string.Empty;
    public string BackupStatusMessage
    {
        get => _backupStatusMessage;
        set => SetProperty(ref _backupStatusMessage, value);
    }

    private string _restoreSourcePath = string.Empty;
    public string RestoreSourcePath
    {
        get => _restoreSourcePath;
        set => SetProperty(ref _restoreSourcePath, value);
    }

    private string _restorePassword = string.Empty;
    public string RestorePassword
    {
        get => _restorePassword;
        set => SetProperty(ref _restorePassword, value);
    }

    private string _restoreStatusMessage = string.Empty;
    public string RestoreStatusMessage
    {
        get => _restoreStatusMessage;
        set => SetProperty(ref _restoreStatusMessage, value);
    }

    private BackupMetadata? _inspectedMetadata;
    public BackupMetadata? InspectedMetadata
    {
        get => _inspectedMetadata;
        private set
        {
            if (SetProperty(ref _inspectedMetadata, value))
            {
                OnPropertyChanged(nameof(HasInspectedMetadata));
            }
        }
    }
    public bool HasInspectedMetadata => InspectedMetadata != null;

    private string _emergencyKitStatusMessage = string.Empty;
    public string EmergencyKitStatusMessage
    {
        get => _emergencyKitStatusMessage;
        set => SetProperty(ref _emergencyKitStatusMessage, value);
    }

    private string _fastUnlockPassword = string.Empty;
    public string FastUnlockPassword
    {
        get => _fastUnlockPassword;
        set => SetProperty(ref _fastUnlockPassword, value);
    }

    private string _fastUnlockStatusMessage = string.Empty;
    public string FastUnlockStatusMessage
    {
        get => _fastUnlockStatusMessage;
        set => SetProperty(ref _fastUnlockStatusMessage, value);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "WPF data binding requires instance property")]
    public bool IsFastUnlockConfigured => InsightKeyHaven.Security.Vault.FastUnlockStorage.IsFastUnlockConfigured();

    public ICommand BrowseBackupDestinationCommand { get; }
    public ICommand CreateBackupCommand { get; }
    public ICommand BrowseRestoreSourceCommand { get; }
    public ICommand InspectBackupCommand { get; }
    public ICommand RestoreBackupCommand { get; }
    public ICommand GenerateEmergencyKitCommand { get; }
    public ICommand EnableFastUnlockCommand { get; }
    public ICommand DisableFastUnlockCommand { get; }

    // Parameterless constructor for screenshot rendering
    public BackupCenterViewModel()
    {
        _backupDestinationPath = @"C:\Backups\KeyHaven_2026-09-21.ikhvault";
        _backupStatusMessage = Services.LocalizationService.T("Backup ready to encrypt and save.", "النسخة الاحتياطية جاهزة للتشفير والحفظ.");
        _restoreSourcePath = @"C:\Backups\KeyHaven_Previous.ikhvault";
        _inspectedMetadata = new BackupMetadata("0.3.0", 2, DateTimeOffset.UtcNow, 40960);
        _restoreStatusMessage = Services.LocalizationService.T("Backup file header verified successfully.", "تم التحقق من ترويسة ملف النسخة الاحتياطية بنجاح.");

        BrowseBackupDestinationCommand = new RelayCommand(() => { });
        CreateBackupCommand = new RelayCommand(() => { });
        BrowseRestoreSourceCommand = new RelayCommand(() => { });
        InspectBackupCommand = new RelayCommand(() => { });
        RestoreBackupCommand = new RelayCommand(() => { });
        GenerateEmergencyKitCommand = new RelayCommand(() => { });
        EnableFastUnlockCommand = new RelayCommand(() => { });
        DisableFastUnlockCommand = new RelayCommand(() => { });
    }

    public BackupCenterViewModel(VaultBackupService backupService, AppPaths appPaths, Action? onRestoreSucceeded = null, VaultService? vaultService = null)
    {
        _backupService = backupService;
        _appPaths = appPaths;
        _onRestoreSucceeded = onRestoreSucceeded;
        _vaultService = vaultService;

        BrowseBackupDestinationCommand = new RelayCommand(BrowseBackupDestination);
        CreateBackupCommand = new AsyncRelayCommand(CreateBackupAsync);
        BrowseRestoreSourceCommand = new RelayCommand(BrowseRestoreSource);
        InspectBackupCommand = new AsyncRelayCommand(InspectBackupAsync);
        RestoreBackupCommand = new AsyncRelayCommand(RestoreBackupAsync);
        GenerateEmergencyKitCommand = new AsyncRelayCommand(GenerateEmergencyKitAsync);
        EnableFastUnlockCommand = new RelayCommand(EnableFastUnlock);
        DisableFastUnlockCommand = new RelayCommand(DisableFastUnlock);
    }

    private void BrowseBackupDestination()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "KeyHaven Encrypted Backup (*.ikhvault)|*.ikhvault",
            DefaultExt = ".ikhvault",
            FileName = $"KeyHaven_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.ikhvault"
        };

        if (dialog.ShowDialog() == true)
        {
            BackupDestinationPath = dialog.FileName;
        }
    }

    private async Task CreateBackupAsync()
    {
        if (_backupService == null || _appPaths == null) return;

        if (string.IsNullOrWhiteSpace(BackupDestinationPath))
        {
            BackupStatusMessage = "يرجى تحديد مسار حفظ النسخة الاحتياطية أولاً.";
            return;
        }

        if (string.IsNullOrEmpty(BackupPassword) || BackupPassword.Length < 8)
        {
            BackupStatusMessage = "كلمة مرور النسخة الاحتياطية يجب ألا تقل عن 8 أحرف.";
            return;
        }

        if (BackupPassword != BackupPasswordConfirm)
        {
            BackupStatusMessage = "كلمتا المرور غير متطابقتين.";
            return;
        }

        BackupStatusMessage = "جارٍ تشفير وحفظ النسخة الاحتياطية...";
        byte[] pwBytes = Encoding.UTF8.GetBytes(BackupPassword);

        try
        {
            await _backupService.CreateBackupAsync(_appPaths.DatabasePath, BackupDestinationPath, pwBytes);
            BackupStatusMessage = "تم حفظ قاعدة البيانات ومفتاح الخزنة المغلف والمرفقات في نسخة مشفرة. احتفظ بكلمة مرور الخزنة الأصلية للاستعادة.";
        }
        catch (Exception ex)
        {
            BackupStatusMessage = $"فشل إنشاء النسخة الاحتياطية: {ex.Message}";
        }
        finally
        {
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(pwBytes);
        }
    }

    private void BrowseRestoreSource()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "KeyHaven Encrypted Backup (*.ikhvault)|*.ikhvault",
            DefaultExt = ".ikhvault"
        };

        if (dialog.ShowDialog() == true)
        {
            RestoreSourcePath = dialog.FileName;
            InspectedMetadata = null;
            RestoreStatusMessage = string.Empty;
        }
    }

    private async Task InspectBackupAsync()
    {
        if (_backupService == null) return;

        if (string.IsNullOrWhiteSpace(RestoreSourcePath) || !File.Exists(RestoreSourcePath))
        {
            RestoreStatusMessage = "ملف النسخة الاحتياطية غير موجود.";
            return;
        }

        if (string.IsNullOrEmpty(RestorePassword))
        {
            RestoreStatusMessage = "يرجى إدخال كلمة مرور النسخة الاحتياطية للمعاينة.";
            return;
        }

        byte[] pwBytes = Encoding.UTF8.GetBytes(RestorePassword);
        try
        {
            InspectedMetadata = await _backupService.ReadBackupMetadataAsync(RestoreSourcePath, pwBytes);
            RestoreStatusMessage = "تمت قراءة بيانات النسخة الاحتياطية والتحقق منها بنجاح.";
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            RestoreStatusMessage = "كلمة مرور النسخة الاحتياطية غير صحيحة، أو الملف تالف.";
            InspectedMetadata = null;
        }
        catch (Exception ex)
        {
            RestoreStatusMessage = $"خطأ أثناء قراءة الملف: {ex.Message}";
            InspectedMetadata = null;
        }
        finally
        {
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(pwBytes);
        }
    }

    private async Task RestoreBackupAsync()
    {
        if (_backupService == null || _appPaths == null) return;

        if (string.IsNullOrWhiteSpace(RestoreSourcePath) || !File.Exists(RestoreSourcePath))
        {
            RestoreStatusMessage = "ملف النسخة الاحتياطية المحدد غير موجود.";
            return;
        }

        if (string.IsNullOrEmpty(RestorePassword))
        {
            RestoreStatusMessage = "يرجى إدخال كلمة مرور النسخة الاحتياطية.";
            return;
        }

        if (_onRestoreSucceeded == null || _vaultService == null)
        {
            RestoreStatusMessage = "تعذرت الاستعادة: يجب ربط إغلاق جلسة الخزنة بعد الاستعادة.";
            return;
        }

        RestoreStatusMessage = "جارٍ استعادة النسخة الاحتياطية والتحقق من سلامتها...";
        byte[] pwBytes = Encoding.UTF8.GetBytes(RestorePassword);

        try
        {
            await _vaultService.RestoreBackupAsync(_backupService, RestoreSourcePath, pwBytes, () =>
            {
                ClearSensitiveData();
                _onRestoreSucceeded.Invoke();
            });
            InsightKeyHaven.Security.Vault.FastUnlockStorage.DisableFastUnlock(Path.Combine(_appPaths.RootDirectory, "auth"));
            RestoreStatusMessage = "تمت الاستعادة وإغلاق الجلسة السابقة. افتح الخزنة بكلمة مرورها الأصلية وقت إنشاء النسخة.";
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            RestoreStatusMessage = "فشلت الاستعادة: كلمة المرور غير صحيحة أو تم التلاعب ببيانات الملف.";
        }
        catch (Exception ex)
        {
            RestoreStatusMessage = $"فشلت عملية الاستعادة: {ex.Message}";
        }
        finally
        {
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(pwBytes);
        }
    }

    private async Task GenerateEmergencyKitAsync()
    {
        var dialog = new SaveFileDialog
        {
            Title = "حفظ وثيقة استعادة الطوارئ (Emergency Recovery Kit)",
            Filter = "وثيقة HTML قابلة للطباعة (*.html)|*.html|كل الملفات (*.*)|*.*",
            FileName = $"InsightKeyHaven_Emergency_Kit_{DateTime.Now:yyyyMMdd}.html"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var vaultPath = _appPaths?.DatabasePath ?? "C:\\AppData\\InsightKeyHaven\\vault.db";
                await EmergencyKitService.GenerateEmergencyKitHtmlAsync(dialog.FileName, vaultPath);
                EmergencyKitStatusMessage = $"تم إنشاء وثيقة الطوارئ بنجاح: {Path.GetFileName(dialog.FileName)}";

                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
                }
                catch
                {
                    // Ignore process start failure if browser not default
                }
            }
            catch (Exception ex)
            {
                EmergencyKitStatusMessage = $"فشل توليد وثيقة الطوارئ: {ex.Message}";
            }
        }
    }

    private void EnableFastUnlock()
    {
        if (string.IsNullOrWhiteSpace(FastUnlockPassword))
        {
            FastUnlockStatusMessage = "يرجى كتابة كلمة المرور الرئيسية الحالية لتأكيد تفعيل الفتح السريع.";
            return;
        }

        if (InsightKeyHaven.Security.Vault.FastUnlockStorage.TrySaveCredential(FastUnlockPassword))
        {
            FastUnlockStatusMessage = "تم تفعيل الفتح السريع بنجاح على هذا الجهاز! يمكنك استخدامه عند فتح الخزنة.";
            FastUnlockPassword = string.Empty;
            OnPropertyChanged(nameof(IsFastUnlockConfigured));
        }
        else
        {
            FastUnlockStatusMessage = "تعذر تفعيل الفتح السريع على هذا النظام.";
        }
    }

    private void DisableFastUnlock()
    {
        InsightKeyHaven.Security.Vault.FastUnlockStorage.DisableFastUnlock();
        FastUnlockPassword = string.Empty;
        FastUnlockStatusMessage = "تم إلغاء الفتح السريع وحذف المفتاح المحلي المشفر من هذا الجهاز.";
        OnPropertyChanged(nameof(IsFastUnlockConfigured));
    }

    public override void ClearSensitiveData()
    {
        BackupPassword = string.Empty;
        BackupPasswordConfirm = string.Empty;
        RestorePassword = string.Empty;
        FastUnlockPassword = string.Empty;
    }
}




