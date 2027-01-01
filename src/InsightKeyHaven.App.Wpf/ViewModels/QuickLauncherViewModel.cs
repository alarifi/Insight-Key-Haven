using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class LauncherResultItemViewModel : ViewModelBase
{
    public string Id { get; }
    public string Category { get; }
    public string IconPath { get; }
    public string Title { get; }
    public string Subtitle { get; private set; }
    public string SecretValue { get; private set; }
    public string ActionLabel { get; }
    public bool IsDesktopAutoType { get; }
    public string UsernameForAutoType { get; private set; }

    public LauncherResultItemViewModel(
        string id,
        string category,
        string iconPath,
        string title,
        string subtitle,
        string secretValue,
        string actionLabel,
        bool isDesktopAutoType = false,
        string usernameForAutoType = "")
    {
        Id = id;
        Category = category;
        IconPath = iconPath;
        Title = title;
        Subtitle = subtitle;
        SecretValue = secretValue;
        ActionLabel = actionLabel;
        IsDesktopAutoType = isDesktopAutoType;
        UsernameForAutoType = usernameForAutoType;
    }
    public override void ClearSensitiveData()
    {
        SecretValue = string.Empty;
        Subtitle = string.Empty;
        UsernameForAutoType = string.Empty;
        OnPropertyChanged(nameof(SecretValue));
        OnPropertyChanged(nameof(Subtitle));
    }
}

public class QuickLauncherViewModel : ViewModelBase
{
    private readonly VaultService _vaultService;
    private readonly ClipboardService _clipboard;
    private readonly Action _onDismiss;
    private readonly Action _onOpenMainWindow;

    private int _searchVersion;
    private ForegroundWindowInfo? _targetWindow;

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                _ = SearchAsync(_searchText);
            }
        }
    }

    private LauncherResultItemViewModel? _selectedItem;
    public LauncherResultItemViewModel? SelectedItem
    {
        get => _selectedItem;
        set => SetProperty(ref _selectedItem, IsVaultLocked ? null : value);
    }

    private bool _isVaultLocked;
    public bool IsVaultLocked
    {
        get => _isVaultLocked;
        set
        {
            if (!SetProperty(ref _isVaultLocked, value)) return;
            if (value)
            {
                ClearSensitiveData();
                _onDismiss();
            }
            ((RelayCommand<LauncherResultItemViewModel>)CopyAndDismissCommand).NotifyCanExecuteChanged();
        }
    }

    private bool _isFeedbackVisible;
    public bool IsFeedbackVisible
    {
        get => _isFeedbackVisible;
        set => SetProperty(ref _isFeedbackVisible, value);
    }

    private string _feedbackText = string.Empty;
    public string FeedbackText
    {
        get => _feedbackText;
        set => SetProperty(ref _feedbackText, value);
    }

    public ObservableCollection<LauncherResultItemViewModel> Results { get; } = new();
    public bool HasResults => Results.Count > 0;

    public ICommand CopyAndDismissCommand { get; }
    public ICommand DismissCommand { get; }
    public ICommand OpenMainWindowCommand { get; }

    public QuickLauncherViewModel(
        VaultService vaultService,
        ClipboardService clipboard,
        Action onDismiss,
        Action onOpenMainWindow)
    {
        _vaultService = vaultService ?? throw new ArgumentNullException(nameof(vaultService));
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        _onDismiss = onDismiss ?? throw new ArgumentNullException(nameof(onDismiss));
        _onOpenMainWindow = onOpenMainWindow ?? throw new ArgumentNullException(nameof(onOpenMainWindow));

        CopyAndDismissCommand = new RelayCommand<LauncherResultItemViewModel>(item =>
        {
            if (IsVaultLocked) return;
            var target = item ?? SelectedItem ?? Results.FirstOrDefault();
            if (target != null && Results.Contains(target) && !string.IsNullOrEmpty(target.SecretValue))
            {
                if (target.IsDesktopAutoType && _targetWindow != null)
                {
                    var hwnd = _targetWindow.Handle;
                    var user = target.UsernameForAutoType;
                    var pass = target.SecretValue;
                    _onDismiss();
                    _ = Task.Run(async () => await DesktopAutoTypeService.AutoTypeToWindowAsync(hwnd, user, pass));
                    return;
                }

                _clipboard.CopySecure(target.SecretValue, 30, target.Title);
                FeedbackText = $"تم نسخ {target.ActionLabel} بنجاح!";
                IsFeedbackVisible = true;
                Task.Delay(350).ContinueWith(_ =>
                {
                    System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                    {
                        IsFeedbackVisible = false;
                        _onDismiss();
                    });
                });
            }
        }, _ => !IsVaultLocked && Results.Count > 0);

        DismissCommand = new RelayCommand(_onDismiss);
        OpenMainWindowCommand = new RelayCommand(() =>
        {
            _onDismiss();
            _onOpenMainWindow();
        });
    }

    public async Task RefreshStateAsync(ForegroundWindowInfo? targetWindow = null)
    {
        _targetWindow = targetWindow;
        SearchText = string.Empty;
        IsFeedbackVisible = false;
        await SearchAsync(string.Empty);
    }

    public override void ClearSensitiveData()
    {
        ++_searchVersion;
        foreach (var result in Results) result.ClearSensitiveData();
        SelectedItem?.ClearSensitiveData();
        Results.Clear();
        SelectedItem = null;
        _searchText = string.Empty;
        OnPropertyChanged(nameof(SearchText));
        IsFeedbackVisible = false;
        FeedbackText = string.Empty;
        OnPropertyChanged(nameof(HasResults));
        ((RelayCommand<LauncherResultItemViewModel>)CopyAndDismissCommand).NotifyCanExecuteChanged();
    }

    public async Task SearchAsync(string query)
    {
        var version = ++_searchVersion;
        Results.Clear();
        SelectedItem = null;
        OnPropertyChanged(nameof(HasResults));
        if (IsVaultLocked) return;
        var q = query?.Trim() ?? string.Empty;

        try
        {
            var searchTasks = new List<LauncherResultItemViewModel>();

            var apps = await _vaultService.ListAppRecordsAsync(false);
            var appMap = apps.ToDictionary(a => a.Id);
            var appAccounts = await _vaultService.ListAllAppAccountsAsync();

            // 0. Desktop App Accounts (pinned first if matching active foreground window)
            var matchedDesktopItems = new List<LauncherResultItemViewModel>();
            var otherDesktopItems = new List<LauncherResultItemViewModel>();
            foreach (var acc in appAccounts)
            {
                if (!appMap.TryGetValue(acc.ApplicationId, out var appRec)) continue;
                bool isFgMatch = DesktopAutoTypeService.IsAppMatch(appRec, _targetWindow);
                string accountId = !string.IsNullOrWhiteSpace(acc.Email) ? acc.Email : acc.Username;
                bool matchesQuery = string.IsNullOrEmpty(q) ||
                                    appRec.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                    (!string.IsNullOrEmpty(acc.Label) && acc.Label.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                                    (!string.IsNullOrEmpty(accountId) && accountId.Contains(q, StringComparison.OrdinalIgnoreCase));

                if (!matchesQuery) continue;

                var vmItem = new LauncherResultItemViewModel(
                    acc.Id,
                    isFgMatch ? "تطبيق نشط (إدخال تلقائي)" : "تطبيق سطح مكتب",
                    "/Assets/Icons/03_apps_grid.png",
                    $"{appRec.Name} • {acc.Label}",
                    accountId,
                    acc.Password,
                    isFgMatch ? "إدخال تلقائي" : "كلمة مرور التطبيق",
                    isDesktopAutoType: isFgMatch && _targetWindow != null,
                    usernameForAutoType: accountId);

                if (isFgMatch) matchedDesktopItems.Add(vmItem);
                else otherDesktopItems.Add(vmItem);
            }

            searchTasks.AddRange(matchedDesktopItems);
            searchTasks.AddRange(otherDesktopItems);

            // 1. Search Logins
            var logins = await _vaultService.ListAllWebsiteLoginsAsync();
            var websites = await _vaultService.ListWebsitesAsync(false);
            var siteNames = websites.ToDictionary(w => w.Id, w => w.Name);

            foreach (var l in logins)
            {
                var site = siteNames.TryGetValue(l.WebsiteId, out var s) ? s : "موقع";
                var matches = string.IsNullOrEmpty(q) ||
                              site.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                              (!string.IsNullOrEmpty(l.Label) && l.Label.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                              (!string.IsNullOrEmpty(l.Username) && l.Username.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                              (!string.IsNullOrEmpty(l.Email) && l.Email.Contains(q, StringComparison.OrdinalIgnoreCase));

                if (matches)
                {
                    searchTasks.Add(new LauncherResultItemViewModel(
                        l.Id,
                        "حساب دخول",
                        "/Assets/Icons/web.png",
                        $"{site} • {l.Label}",
                        !string.IsNullOrEmpty(l.Username) ? l.Username : l.Email,
                        l.Password,
                        "كلمة المرور"
                    ));
                }
            }

            // 2. Search Licenses
            var licenses = await _vaultService.ListAllLicensesAsync();
            var appNames = apps.ToDictionary(a => a.Id, a => a.Name);

            foreach (var lic in licenses)
            {
                var app = appNames.TryGetValue(lic.ApplicationId ?? "", out var a) ? a : "تطبيق";
                var matches = string.IsNullOrEmpty(q) ||
                              app.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                              (!string.IsNullOrEmpty(lic.Serial) && lic.Serial.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                              (!string.IsNullOrEmpty(lic.LicenseType) && lic.LicenseType.Contains(q, StringComparison.OrdinalIgnoreCase));

                if (matches)
                {
                    searchTasks.Add(new LauncherResultItemViewModel(
                        lic.Id,
                        "ترخيص وتفعيل",
                        "/Assets/Icons/license.png",
                        $"{app} • {lic.LicenseType}",
                        !string.IsNullOrEmpty(lic.Serial) ? lic.Serial : lic.ActivationCode,
                        !string.IsNullOrEmpty(lic.Serial) ? lic.Serial : lic.ActivationCode,
                        "الرقم التسلسلي"
                    ));
                }
            }

            // 3. Search Secure Notes
            var notes = await _vaultService.ListSecureNotesAsync(false);
            foreach (var note in notes)
            {
                var matches = string.IsNullOrEmpty(q) ||
                              note.Title.Contains(q, StringComparison.OrdinalIgnoreCase);

                if (matches)
                {
                    searchTasks.Add(new LauncherResultItemViewModel(
                        note.Id,
                        "ملاحظة سرية",
                        "/Assets/Icons/note.png",
                        note.Title,
                        note.SecretType ?? "ملاحظة آمنة",
                        note.SecretValue,
                        "الملاحظة"
                    ));
                }
            }

            if (IsVaultLocked || version != _searchVersion) return;
            var topResults = searchTasks.Take(12).ToList();
            foreach (var r in topResults)
            {
                Results.Add(r);
            }

            SelectedItem = Results.FirstOrDefault();
            OnPropertyChanged(nameof(HasResults));
            ((RelayCommand<LauncherResultItemViewModel>)CopyAndDismissCommand).NotifyCanExecuteChanged();
        }
        catch
        {
            // Vault locked or error handling
            if (version == _searchVersion) IsVaultLocked = true;
        }
    }
}
