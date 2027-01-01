using System;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public enum NavigationSection
{
    Dashboard,
    Websites,
    Applications,
    Licenses,
    SecureNotes,
    PaymentCards,
    Documents,
    Favorites,
    Trash,
    Search,
    QuickAdd,
    SecurityCenter,
    PasswordGenerator,
    BackupCenter,
    CsvImport,
    VaultCleanup,
    Settings
}

public class MainWindowViewModel : ViewModelBase, IDisposable
{
    private readonly VaultCoordinator _coordinator;
    private readonly VaultService _vaultService;
    private readonly RecentItemsService _recentItems;
    private readonly ClipboardService _clipboard;

    private readonly UserSettingsService _userSettings;
    private readonly BrowserExtensionService? _browserExtensionService;
    private readonly VaultIpcServer? _ipcServer;

    public UserSettingsService UserSettings => _userSettings;

    public VaultService VaultService => _vaultService;
    public ClipboardService Clipboard => _clipboard;

    // High-performance page ViewModel caching (prevents repeated database query and UI freezes)
    private DashboardViewModel? _cachedDashboardVm;
    private WebsiteListViewModel? _cachedWebsitesVm;
    private AppListViewModel? _cachedAppsVm;
    private LicenseListViewModel? _cachedLicensesVm;
    private SecureNoteListViewModel? _cachedNotesVm;
    private PaymentCardListViewModel? _cachedPaymentCardsVm;
    private DocumentsViewModel? _cachedDocsVm;
    private FavoritesViewModel? _cachedFavoritesVm;
    private TrashViewModel? _cachedTrashVm;
    private SecurityCenterViewModel? _cachedSecurityVm;
    private PasswordGeneratorViewModel? _cachedPasswordGenVm;
    private BackupCenterViewModel? _cachedBackupVm;
    private ImportCenterViewModel? _cachedImportVm;
    private VaultCleanupViewModel? _cachedCleanupVm;
    private SettingsViewModel? _cachedSettingsVm;

    private ViewModelBase? _currentViewModel;
    public ViewModelBase? CurrentViewModel
    {
        get => _currentViewModel;
        set
        {
            _currentViewModel?.ClearSensitiveData();
            SetProperty(ref _currentViewModel, value);
        }
    }

    private NavigationSection _currentSection;
    public NavigationSection CurrentSection
    {
        get => _currentSection;
        set => SetProperty(ref _currentSection, value);
    }

    public bool IsUnlocked => _coordinator?.IsUnlocked ?? false;
    public event Action<bool>? UnlockedStateChanged;

    public ICommand NavigateToDashboardCommand { get; }
    public ICommand NavigateToWebsitesCommand { get; }
    public ICommand NavigateToAppsCommand { get; }
    public ICommand NavigateToLicensesCommand { get; }
    public ICommand NavigateToSecureNotesCommand { get; }
    public ICommand NavigateToPaymentCardsCommand { get; }
    public ICommand NavigateToDocumentsCommand { get; }
    public ICommand NavigateToFavoritesCommand { get; }
    public ICommand NavigateToTrashCommand { get; }
    public ICommand NavigateToSearchCommand { get; }
    public ICommand NavigateToQuickAddCommand { get; }
    public ICommand NavigateToSecurityCenterCommand { get; }
    public ICommand NavigateToPasswordGeneratorCommand { get; }
    public ICommand NavigateToBackupCenterCommand { get; }
    public ICommand NavigateToCsvImportCommand { get; }
    public ICommand NavigateToVaultCleanupCommand { get; }
    public ICommand NavigateToSettingsCommand { get; }

    private bool _isToastVisible;
    public bool IsToastVisible
    {
        get => _isToastVisible;
        private set => SetProperty(ref _isToastVisible, value);
    }

    private string _toastMessage = string.Empty;
    public string ToastMessage
    {
        get => _toastMessage;
        private set => SetProperty(ref _toastMessage, value);
    }

    private int _toastCountdown;
    public int ToastCountdown
    {
        get => _toastCountdown;
        private set => SetProperty(ref _toastCountdown, value);
    }

    public ICommand ClearClipboardNowCommand { get; }
    public ICommand DismissToastCommand { get; }

    public MainWindowViewModel() : this(null!, null!, new RecentItemsService(), new ClipboardService())
    {
    }

    public MainWindowViewModel(
        VaultCoordinator coordinator,
        VaultService vaultService,
        RecentItemsService recentItems,
        ClipboardService clipboard,
        UserSettingsService? userSettings = null,
        BrowserExtensionService? extensionService = null,
        VaultIpcServer? ipcServer = null)
    {
        _coordinator = coordinator;
        _vaultService = vaultService;
        _recentItems = recentItems;
        _clipboard = clipboard;
        _userSettings = userSettings ?? new UserSettingsService(new AppPaths());
        _browserExtensionService = extensionService;
        _ipcServer = ipcServer;
        if (_ipcServer != null) _ipcServer.LockRequested += LockVault;
        ApplyClipboardSettings(_userSettings.Current);
        _userSettings.SettingsChanged += ApplyClipboardSettings;

        NavigateToDashboardCommand = new RelayCommand(NavigateToDashboard);
        NavigateToWebsitesCommand = new RelayCommand(NavigateToWebsites);
        NavigateToAppsCommand = new RelayCommand(NavigateToApps);
        NavigateToLicensesCommand = new RelayCommand(NavigateToLicenses);
        NavigateToSecureNotesCommand = new RelayCommand(NavigateToSecureNotes);
        NavigateToPaymentCardsCommand = new RelayCommand(NavigateToPaymentCards);
        NavigateToDocumentsCommand = new RelayCommand(NavigateToDocuments);
        NavigateToFavoritesCommand = new RelayCommand(NavigateToFavorites);
        NavigateToTrashCommand = new RelayCommand(NavigateToTrash);
        NavigateToSearchCommand = new RelayCommand(NavigateToSearch);
        NavigateToQuickAddCommand = new RelayCommand(NavigateToQuickAdd);
        NavigateToSecurityCenterCommand = new RelayCommand(NavigateToSecurityCenter);
        NavigateToPasswordGeneratorCommand = new RelayCommand(NavigateToPasswordGenerator);
        NavigateToBackupCenterCommand = new RelayCommand(NavigateToBackupCenter);
        NavigateToCsvImportCommand = new RelayCommand(NavigateToCsvImport);
        NavigateToVaultCleanupCommand = new RelayCommand(NavigateToVaultCleanup);
        NavigateToSettingsCommand = new RelayCommand(NavigateToSettings);

        _clipboard.Copied += (label, seconds) =>
        {
            ToastMessage = $"تم نسخ {label} بأمان إلى الحافظة";
            ToastCountdown = seconds;
            IsToastVisible = true;
        };

        _clipboard.CountdownTick += seconds =>
        {
            ToastCountdown = seconds;
            if (seconds <= 0)
            {
                IsToastVisible = false;
            }
        };

        _clipboard.Cleared += () =>
        {
            IsToastVisible = false;
        };

        ClearClipboardNowCommand = new RelayCommand(() =>
        {
            _clipboard.ClearIfOwned();
            IsToastVisible = false;
        });

        DismissToastCommand = new RelayCommand(() =>
        {
            IsToastVisible = false;
        });
    }

    public string AutoLockDescription => _userSettings.Current.AutoLockMinutes <= 0
        ? "القفل التلقائي معطل" : $"القفل التلقائي بعد {_userSettings.Current.AutoLockMinutes} دقيقة من الخمول";

    private void ApplyClipboardSettings(UserSettings settings)
    {
        _clipboard.ClearAfterSeconds = Math.Clamp(settings.ClipboardClearSeconds, 1, 3600);
        OnPropertyChanged(nameof(AutoLockDescription));
    }

    public Task InitializeAsync()
    {
        if (_coordinator.IsUnlocked)
        {
            NavigateToDashboard();
        }
        else if (!_coordinator.VaultExists)
        {
            ShowCreateVault();
        }
        else
        {
            ShowUnlock();
        }
        return Task.CompletedTask;
    }

    private void ShowUnlock()
    {
        CurrentSection = NavigationSection.Dashboard;
        CurrentViewModel = new UnlockViewModel(async (pw, ct) =>
        {
            var result = await _coordinator.TryUnlockAsync(pw, ct);
            if (result)
            {
                UnlockedStateChanged?.Invoke(true);
                OnPropertyChanged(nameof(IsUnlocked));
                NavigateToDashboard();
            }
            return result;
        });
    }

    private void ShowCreateVault()
    {
        CurrentSection = NavigationSection.Dashboard;
        CurrentViewModel = new CreateVaultViewModel(async (pw, ct) =>
        {
            await _coordinator.CreateVaultAsync(pw, ct);
            UnlockedStateChanged?.Invoke(true);
            OnPropertyChanged(nameof(IsUnlocked));
            NavigateToDashboard();
        });
    }

    public void LockVault()
    {
        _coordinator.Lock();
        _recentItems.Clear();
        _clipboard.ClearIfOwned();
        ClearCachedViewModels();
        UnlockedStateChanged?.Invoke(false);
        OnPropertyChanged(nameof(IsUnlocked));
        ShowUnlock();
    }

    private void ClearCachedViewModels()
    {
        _cachedDashboardVm?.ClearSensitiveData();
        _cachedWebsitesVm?.ClearSensitiveData();
        _cachedAppsVm?.ClearSensitiveData();
        _cachedLicensesVm?.ClearSensitiveData();
        _cachedNotesVm?.ClearSensitiveData();
        _cachedDocsVm?.ClearSensitiveData();
        _cachedFavoritesVm?.ClearSensitiveData();
        _cachedTrashVm?.ClearSensitiveData();
        _cachedSecurityVm?.ClearSensitiveData();
        _cachedPasswordGenVm?.ClearSensitiveData();
        _cachedBackupVm?.ClearSensitiveData();
        _cachedImportVm?.ClearSensitiveData();
        _cachedCleanupVm?.ClearSensitiveData();
        _cachedSettingsVm?.ClearSensitiveData();

        _cachedDashboardVm = null;
        _cachedWebsitesVm = null;
        _cachedAppsVm = null;
        _cachedLicensesVm = null;
        _cachedNotesVm = null;
        _cachedDocsVm = null;
        _cachedFavoritesVm = null;
        _cachedTrashVm = null;
        _cachedSecurityVm = null;
        _cachedPasswordGenVm = null;
        _cachedBackupVm = null;
        _cachedImportVm = null;
        _cachedCleanupVm = null;
        _cachedSettingsVm = null;
    }

    public void InvalidateVaultData()
    {
        _cachedLicensesVm?.NotifyDataChanged();
        _cachedAppsVm?.NotifyDataChanged();
        _cachedWebsitesVm = null;
        _cachedNotesVm = null;
        _cachedDocsVm = null;
        _cachedFavoritesVm = null;
        _cachedTrashVm = null;
        _cachedDashboardVm = null;
    }

    public void NavigateToDashboard()
    {
        CurrentSection = NavigationSection.Dashboard;
        if (_cachedDashboardVm == null)
        {
            _cachedDashboardVm = new DashboardViewModel(_vaultService, LockVault, _coordinator?.VaultLocation ?? string.Empty, _recentItems, section => 
            {
                switch (section)
                {
                    case "Websites": NavigateToWebsites(); break;
                    case "Applications": NavigateToApps(); break;
                    case "Licenses": NavigateToLicenses(); break;
                    case "SecureNotes": NavigateToSecureNotes(); break;
                    case "Documents": NavigateToDocuments(); break;
                    case "QuickAdd": NavigateToQuickAdd(); break;
                    case "Search": NavigateToSearch(); break;
                }
            });
            _ = _cachedDashboardVm.LoadAsync();
        }
        CurrentViewModel = _cachedDashboardVm;
    }

    public void NavigateToDocuments()
    {
        CurrentSection = NavigationSection.Documents;
        if (_cachedDocsVm == null)
        {
            _cachedDocsVm = new DocumentsViewModel(_vaultService);
            _ = _cachedDocsVm.LoadAsync();
        }
        CurrentViewModel = _cachedDocsVm;
    }

    public void NavigateToWebsites()
    {
        CurrentSection = NavigationSection.Websites;
        if (_cachedWebsitesVm == null)
        {
            _cachedWebsitesVm = new WebsiteListViewModel(_vaultService, id => NavigateToWebsiteDetail(id), _clipboard);
            _ = _cachedWebsitesVm.LoadAsync();
        }
        CurrentViewModel = _cachedWebsitesVm;
    }

    public void NavigateToWebsiteDetail(string? websiteId)
    {
        var vm = new WebsiteDetailViewModel(_vaultService, _clipboard, () =>
        {
            InvalidateVaultData();
            NavigateToWebsites();
        });
        if (websiteId != null) _ = vm.LoadAsync(websiteId);
        CurrentViewModel = vm;
    }

    public void NavigateToApps()
    {
        CurrentSection = NavigationSection.Applications;
        if (_cachedAppsVm == null)
        {
            _cachedAppsVm = new AppListViewModel(_vaultService, id => NavigateToAppDetail(id), _clipboard);
            _ = _cachedAppsVm.LoadAsync();
        }
        CurrentViewModel = _cachedAppsVm;
    }

    public void NavigateToLicenses()
    {
        CurrentSection = NavigationSection.Licenses;
        if (_cachedLicensesVm == null)
        {
            _cachedLicensesVm = new LicenseListViewModel(_vaultService, id => NavigateToAppDetail(id), _clipboard);
            _ = _cachedLicensesVm.LoadAsync();
        }
        CurrentViewModel = _cachedLicensesVm;
    }

    public void NavigateToAppDetail(string? appId)
    {
        var vm = new AppDetailViewModel(_vaultService, _clipboard, () =>
        {
            InvalidateVaultData();
            NavigateToApps();
        });
        if (appId != null) _ = vm.LoadAsync(appId);
        CurrentViewModel = vm;
    }

    public void NavigateToSecureNotes()
    {
        CurrentSection = NavigationSection.SecureNotes;
        if (_cachedNotesVm == null)
        {
            _cachedNotesVm = new SecureNoteListViewModel(_vaultService, id => NavigateToSecureNoteDetail(id));
            _ = _cachedNotesVm.LoadAsync();
        }
        CurrentViewModel = _cachedNotesVm;
    }

    public void NavigateToPaymentCards()
    {
        CurrentSection = NavigationSection.PaymentCards;
        if (_cachedPaymentCardsVm == null)
        {
            _cachedPaymentCardsVm = new PaymentCardListViewModel(_vaultService, _clipboard);
            _ = _cachedPaymentCardsVm.LoadAsync();
        }
        CurrentViewModel = _cachedPaymentCardsVm;
    }

    public void NavigateToSecureNoteDetail(string? noteId)
    {
        var vm = new SecureNoteDetailViewModel(_vaultService, _clipboard, () =>
        {
            InvalidateVaultData();
            NavigateToSecureNotes();
        });
        if (noteId != null) _ = vm.LoadAsync(noteId);
        CurrentViewModel = vm;
    }

    public void NavigateToFavorites()
    {
        CurrentSection = NavigationSection.Favorites;
        if (_cachedFavoritesVm == null)
        {
            _cachedFavoritesVm = new FavoritesViewModel(_vaultService, NavigateToItem);
            _ = _cachedFavoritesVm.LoadAsync();
        }
        CurrentViewModel = _cachedFavoritesVm;
    }

    public void NavigateToTrash()
    {
        CurrentSection = NavigationSection.Trash;
        if (_cachedTrashVm == null)
        {
            _cachedTrashVm = new TrashViewModel(_vaultService);
            _ = _cachedTrashVm.LoadAsync();
        }
        CurrentViewModel = _cachedTrashVm;
    }

    public void NavigateToSearch()
    {
        CurrentSection = NavigationSection.Search;
        CurrentViewModel = new SearchViewModel(_vaultService, NavigateToItem);
    }

    public void NavigateToItem(string id, string itemType)
    {
        switch (itemType)
        {
            case "website":
                NavigateToWebsiteDetail(id);
                break;
            case "application":
                NavigateToAppDetail(id);
                break;
            case "secure_note":
                NavigateToSecureNoteDetail(id);
                break;
            case "document":
                NavigateToDocuments();
                break;
            case "website_login":
                NavigateToWebsites();
                break;
            case "license_entry":
                NavigateToLicenses();
                break;
            default:
                NavigateToDashboard();
                break;
        }
    }

    public void NavigateToQuickAdd()
    {
        CurrentSection = NavigationSection.QuickAdd;
        CurrentViewModel = new QuickAddViewModel(_vaultService, NavigateToDashboard, NavigateToDashboard);
    }

    public void NavigateToSecurityCenter()
    {
        CurrentSection = NavigationSection.SecurityCenter;
        var analyzer = new InsightKeyHaven.Security.PasswordHealth.PasswordHealthAnalyzer();
        var vm = new SecurityCenterViewModel(_vaultService, analyzer, async (id, type) =>
        {
            if (type == Core.VaultItemType.WebsiteLogin || type == Core.VaultItemType.Website)
            {
                var logins = await _vaultService.ListAllWebsiteLoginsAsync();
                var match = logins.FirstOrDefault(l => l.Id == id);
                NavigateToWebsiteDetail(match?.WebsiteId ?? id);
            }
            else
            {
                var accounts = await _vaultService.ListAllAppAccountsAsync();
                var match = accounts.FirstOrDefault(a => a.Id == id);
                NavigateToAppDetail(match?.ApplicationId ?? id);
            }
        });
        _ = vm.RunAuditAsync();
        CurrentViewModel = vm;
    }

    public void NavigateToPasswordGenerator()
    {
        CurrentSection = NavigationSection.PasswordGenerator;
        CurrentViewModel = new PasswordGeneratorViewModel(_clipboard);
    }

    public void NavigateToBackupCenter()
    {
        CurrentSection = NavigationSection.BackupCenter;
        var deriver = new InsightKeyHaven.Security.Cryptography.Argon2idKeyDeriver();
        var cipher = new InsightKeyHaven.Security.Cryptography.AesGcmCipher();
        var backupService = new InsightKeyHaven.Security.Cryptography.VaultBackupService(deriver, cipher);
        var paths = _vaultService.Paths;
        CurrentViewModel = new BackupCenterViewModel(backupService, paths, () => LockVault(), _vaultService);
    }

    public void NavigateToCsvImport()
    {
        CurrentSection = NavigationSection.CsvImport;
        CurrentViewModel = new ImportCenterViewModel(_vaultService, section =>
        {
            switch (section)
            {
                case "Websites": NavigateToWebsites(); break;
                case "Applications": NavigateToApps(); break;
                case "SecureNotes": NavigateToSecureNotes(); break;
            }
        });
    }

    public void NavigateToVaultCleanup()
    {
        CurrentSection = NavigationSection.VaultCleanup;
        var vm = new VaultCleanupViewModel(_vaultService, NavigateToDashboard);
        CurrentViewModel = vm;
    }

    public void NavigateToSettings()
    {
        CurrentSection = NavigationSection.Settings;
        var deriver = new InsightKeyHaven.Security.Cryptography.Argon2idKeyDeriver();
        var cipher = new InsightKeyHaven.Security.Cryptography.AesGcmCipher();
        var backupService = new InsightKeyHaven.Security.Cryptography.VaultBackupService(deriver, cipher);
        var paths = _vaultService.Paths;
        CurrentViewModel = new SettingsViewModel(_userSettings, _coordinator, paths, backupService, _browserExtensionService) { OpenBackupCenter = NavigateToBackupCenter };
    }

    public void Dispose()
    {
        if (_ipcServer != null) _ipcServer.LockRequested -= LockVault;
        _userSettings.SettingsChanged -= ApplyClipboardSettings;
        _coordinator.Dispose();
        GC.SuppressFinalize(this);
    }
}
