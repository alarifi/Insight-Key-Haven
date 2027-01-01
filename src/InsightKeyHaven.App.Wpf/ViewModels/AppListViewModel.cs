using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public record VendorFilterItem(string Key, string DisplayLabel, int Count);

public class VendorGroupViewModel : ViewModelBase
{
    public string VendorName { get; }
    public string Subtitle => Services.LocalizationService.T(
        $"{Apps.Count} {(Apps.Count == 1 ? "app" : "apps")}",
        $"{Apps.Count} منتجات");
    public string VendorIconUri => LocalIconService.GetVendorIconUri(VendorName);
    public ObservableCollection<AppRowViewModel> Apps { get; } = new();

    private bool _isExpanded = true;
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public ICommand ToggleExpandCommand { get; }

    public VendorGroupViewModel(string vendorName, IEnumerable<AppRowViewModel>? apps = null)
    {
        VendorName = string.IsNullOrWhiteSpace(vendorName) ? Services.LocalizationService.T("Uncategorized", "غير مصنف") : vendorName;
        if (apps != null)
        {
            foreach (var a in apps) Apps.Add(a);
        }
        ToggleExpandCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
    }
}

public class AppListViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;
    private readonly ClipboardService? _clipboard;
    private readonly Action<string?> _navigateToDetail;
    private readonly List<AppRowViewModel> _allApps = new();

    public ObservableRangeCollection<AppRowViewModel> Items { get; } = new();
    public ObservableRangeCollection<VendorGroupViewModel> VendorGroups { get; } = new();
    public ObservableCollection<VendorFilterItem> VendorFilters { get; } = new();
    public ObservableCollection<string> Brands { get; } = new();
    public ObservableCollection<AppRecord> AvailableApps { get; } = new();

    public bool HasItems => Items.Count > 0;

    private VendorFilterItem? _selectedVendorFilter;
    public VendorFilterItem? SelectedVendorFilter
    {
        get => _selectedVendorFilter;
        set
        {
            if (SetProperty(ref _selectedVendorFilter, value))
            {
                ApplyFilter();
            }
        }
    }

    private static string AllLabel => Services.LocalizationService.T("All", "الكل");
    private static string UncategorizedLabel => Services.LocalizationService.T("Uncategorized", "غير مصنف");
    private string _selectedBrand = AllLabel;
    public string SelectedBrand
    {
        get => _selectedBrand;
        set
        {
            if (SetProperty(ref _selectedBrand, value))
            {
                var match = VendorFilters.FirstOrDefault(f => string.Equals(f.Key, value, StringComparison.OrdinalIgnoreCase));
                if (match != null) SelectedVendorFilter = match;
                else ApplyFilter();
            }
        }
    }

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                OnPropertyChanged(nameof(HasSearchText));
                ApplyFilter();
            }
        }
    }

    public bool HasSearchText => !string.IsNullOrWhiteSpace(_searchText);

    // Modal: Add Account
    private bool _showAddAccountModal;
    public bool ShowAddAccountModal { get => _showAddAccountModal; set => SetProperty(ref _showAddAccountModal, value); }
    private AppRecord? _selectedAppForAccount;
    public AppRecord? SelectedAppForAccount { get => _selectedAppForAccount; set => SetProperty(ref _selectedAppForAccount, value); }
    public string NewAccountLabel { get; set; } = "حساب مستخدم";
    public string NewAccountEmail { get; set; } = string.Empty;
    public string NewAccountUsername { get; set; } = string.Empty;
    public string NewAccountPassword { get; set; } = string.Empty;
    public string NewAccountTotp { get; set; } = string.Empty;
    public string NewAccountNotes { get; set; } = string.Empty;

    // Modal: Add License
    private bool _showAddLicenseModal;
    public bool ShowAddLicenseModal { get => _showAddLicenseModal; set => SetProperty(ref _showAddLicenseModal, value); }
    private AppRecord? _selectedAppForLicense;
    public AppRecord? SelectedAppForLicense { get => _selectedAppForLicense; set => SetProperty(ref _selectedAppForLicense, value); }
    public string NewLicenseType { get; set; } = "Retail";
    public string NewLicenseSerial { get; set; } = string.Empty;
    public string NewLicenseActivationCode { get; set; } = string.Empty;
    public string NewLicenseEmail { get; set; } = string.Empty;
    public EmailRequirement NewLicenseEmailReq { get; set; } = EmailRequirement.NotRequired;
    public string NewLicenseVersion { get; set; } = string.Empty;
    public string NewLicenseNotes { get; set; } = string.Empty;

    public ICommand AddCommand { get; }
    public ICommand OpenAddAccountCommand { get; }
    public ICommand OpenAddLicenseCommand { get; }
    public ICommand ConfirmModalAccountCommand { get; }
    public ICommand CancelModalAccountCommand { get; }
    public ICommand ConfirmModalLicenseCommand { get; }
    public ICommand CancelModalLicenseCommand { get; }

    public ICommand EditCommand { get; }
    public ICommand TrashCommand { get; }
    public ICommand DeleteCommand => TrashCommand;
    public ICommand RestoreCommand { get; }
    public ICommand ClearSearchCommand { get; }
    public ICommand SelectBrandCommand { get; }

    // Parameterless constructor for screenshot rendering and tests
    public AppListViewModel()
    {
        _vaultService = null;
        _clipboard = null;
        _navigateToDetail = _ => { };

        AddCommand = new RelayCommand(() => { });
        OpenAddAccountCommand = new RelayCommand(() => { });
        OpenAddLicenseCommand = new RelayCommand(() => { });
        ConfirmModalAccountCommand = new RelayCommand(() => { });
        CancelModalAccountCommand = new RelayCommand(() => { });
        ConfirmModalLicenseCommand = new RelayCommand(() => { });
        CancelModalLicenseCommand = new RelayCommand(() => { });

        EditCommand = new RelayCommand<AppRowViewModel>(_ => { });
        TrashCommand = new RelayCommand<AppRowViewModel>(_ => { });
        RestoreCommand = new RelayCommand<AppRowViewModel>(_ => { });
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
        SelectBrandCommand = new RelayCommand<string>(b => SelectedBrand = b ?? AllLabel);

        Brands.Add(AllLabel);
        Brands.Add("SoftOrbits");
        Brands.Add("Microsoft");
        Brands.Add("Adobe");

        InitializeSampleData();
    }

    private void InitializeSampleData()
    {
        var now = DateTimeOffset.UtcNow;
        var acc1 = new AppAccount("a1", "app1", "حساب الشركة", "demo@example.test", "adobe_designer", "P@ssw0rd2024!", string.Empty, string.Empty, "حساب الفريق الرئيسي", now, now, "JBSWY3DPEHPK3PXP");
        var acc2 = new AppAccount("a2", "app1", "حساب العمل الشخصي", "demo@example.test", "hamouda_dev", "Vault#Secret99", string.Empty, string.Empty, "حساب التطوير", now, now, string.Empty);

        var accRow1 = new AppAccountRowViewModel(acc1, null) { RowIndex = 1 };
        var accRow2 = new AppAccountRowViewModel(acc2, null) { RowIndex = 2 };

        var appRec1 = new AppRecord("app1", "Adobe Photoshop", "Adobe", "v25.0", "تصميم وجرافيك", string.Empty, string.Empty, string.Empty, "برنامج تحرير وتعديل الصور الاحترافي", Array.Empty<string>(), false, now, now, null);
        var rowVm1 = new AppRowViewModel(
            appRec1,
            2,
            new[] { accRow1, accRow2 },
            Array.Empty<LicenseRowViewModel>(),
            Array.Empty<AppSecretRowViewModel>(),
            _ => { }, _ => Task.CompletedTask, _ => { }, _ => { }, _ => Task.CompletedTask, _ => Task.CompletedTask, _ => Task.CompletedTask)
        {
            IsExpanded = true
        };

        var appRec2 = new AppRecord("app2", "Microsoft Office 365", "Microsoft", "v16.0", "حزمة إنتاجية", string.Empty, string.Empty, string.Empty, "حزمة وتطبيقات المكتب والإنتاجية", Array.Empty<string>(), false, now, now, null);
        var acc3 = new AppAccount("a3", "app2", "حساب المؤسسة", "demo@example.test", "corp_admin", "CorpPass2025$", string.Empty, string.Empty, "حساب ترخيص أوفيس للشركة", now, now, "NBSWY3DPEHPK3PXP");
        var accRow3 = new AppAccountRowViewModel(acc3, null) { RowIndex = 1 };
        var rowVm2 = new AppRowViewModel(
            appRec2,
            1,
            new[] { accRow3 },
            Array.Empty<LicenseRowViewModel>(),
            Array.Empty<AppSecretRowViewModel>(),
            _ => { }, _ => Task.CompletedTask, _ => { }, _ => { }, _ => Task.CompletedTask, _ => Task.CompletedTask, _ => Task.CompletedTask)
        {
            IsExpanded = false
        };

        _allApps.Add(rowVm1);
        _allApps.Add(rowVm2);

        ApplyFilter();
    }

    public AppListViewModel(VaultService vaultService, Action<string?> navigateToDetail, ClipboardService? clipboard = null)
    {
        _vaultService = vaultService;
        _clipboard = clipboard;
        _navigateToDetail = navigateToDetail;

        AddCommand = new RelayCommand(() => _navigateToDetail(null));
        OpenAddAccountCommand = new RelayCommand(OpenAddAccountModalAction);
        OpenAddLicenseCommand = new RelayCommand(OpenAddLicenseModalAction);
        ConfirmModalAccountCommand = new AsyncRelayCommand(ConfirmModalAccountAsync);
        CancelModalAccountCommand = new RelayCommand(() => ShowAddAccountModal = false);
        ConfirmModalLicenseCommand = new AsyncRelayCommand(ConfirmModalLicenseAsync);
        CancelModalLicenseCommand = new RelayCommand(() => ShowAddLicenseModal = false);

        EditCommand = new RelayCommand<AppRowViewModel>(item => {
            if (item != null) _navigateToDetail(item.Id);
        });
        TrashCommand = new AsyncRelayCommand<AppRowViewModel>(async (item, ct) => {
            if (item != null && _vaultService != null)
            {
                await _vaultService.SoftDeleteAsync(item.Id, ct);
                await LoadAsync();
            }
        });
        RestoreCommand = new AsyncRelayCommand<AppRowViewModel>(async (item, ct) => {
            if (item != null && _vaultService != null)
            {
                await _vaultService.RestoreFromTrashAsync(item.Id, ct);
                await LoadAsync();
            }
        });
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
        SelectBrandCommand = new RelayCommand<string>(b => {
            var brand = b ?? AllLabel;
            var match = VendorFilters.FirstOrDefault(f => string.Equals(f.Key, brand, StringComparison.OrdinalIgnoreCase));
            if (match != null) SelectedVendorFilter = match;
            else SelectedBrand = brand;
        });
    }

    public void NotifyDataChanged() => _ = LoadAsync();

    public async Task LoadAsync()
    {
        if (_vaultService == null) return;
        _allApps.Clear();
        AvailableApps.Clear();

        var apps = await _vaultService.ListAppRecordsAsync(false);
        foreach (var app in apps) AvailableApps.Add(app);

        var accounts = await _vaultService.ListAllAppAccountsAsync();
        var licenses = await _vaultService.ListAllLicensesAsync();
        var secrets = await _vaultService.ListAllAppSecretsAsync();
        var versionCounts = await _vaultService.GetChildCountsByParentAsync("app_version");

        var accountsByApp = accounts
            .GroupBy(a => a.ApplicationId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var licensesByApp = licenses
            .GroupBy(l => l.ApplicationId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var secretsByApp = secrets
            .GroupBy(s => s.ApplicationId)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var a in apps)
        {
            var count = versionCounts.TryGetValue(a.Id, out var c) ? c : 0;
            
            var appAccounts = accountsByApp.TryGetValue(a.Id, out var accList)
                ? accList.Select((acc, idx) => {
                    var vm = new AppAccountRowViewModel(acc, _clipboard, a.ExecutablePath);
                    vm.RowIndex = idx + 1;
                    return vm;
                }).ToList()
                : new List<AppAccountRowViewModel>();

            var appLicenses = licensesByApp.TryGetValue(a.Id, out var licList)
                ? licList.Select((lic, idx) => {
                    var vm = new LicenseRowViewModel(lic, _clipboard);
                    vm.RowIndex = idx + 1;
                    return vm;
                }).ToList()
                : new List<LicenseRowViewModel>();

            var appSecrets = secretsByApp.TryGetValue(a.Id, out var secList)
                ? secList.Select((sec, idx) => {
                    var vm = new AppSecretRowViewModel(sec, _clipboard);
                    vm.RowIndex = idx + 1;
                    return vm;
                }).ToList()
                : new List<AppSecretRowViewModel>();

            var rowVm = new AppRowViewModel(
                a,
                count,
                appAccounts,
                appLicenses,
                appSecrets,
                id => _navigateToDetail(id),
                async (id) => {
                    await _vaultService.SoftDeleteAsync(id);
                    await LoadAsync();
                },
                id => OpenAddAccountForApp(id),
                id => OpenAddLicenseForApp(id),
                async (accId) => await _vaultService.DeleteAppAccountAsync(accId),
                async (licId) => await _vaultService.DeleteLicenseEntryAsync(licId),
                async (secId) => await _vaultService.DeleteAppSecretAsync(secId));

            _allApps.Add(rowVm);
        }

        // Build Vendor Filter Items from desktop login apps (exclude license-only apps)
        var visibleBase = _allApps.Where(a => !a.IsLicenseOnlyApp).ToList();
        VendorFilters.Clear();
        Brands.Clear();

        var vendors = visibleBase
            .Where(a => !string.IsNullOrWhiteSpace(a.Vendor))
            .GroupBy(a => a.Vendor.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key)
            .ToList();

        int unclassifiedCount = visibleBase.Count(a => string.IsNullOrWhiteSpace(a.Vendor));
        int totalVendors = vendors.Count + (unclassifiedCount > 0 ? 1 : 0);

        var allItem = new VendorFilterItem("ALL", Services.LocalizationService.T($"All Vendors ({totalVendors})", $"كل الشركات ({totalVendors})"), totalVendors);
        VendorFilters.Add(allItem);
        Brands.Add(AllLabel);

        foreach (var g in vendors)
        {
            var item = new VendorFilterItem(g.Key, $"{g.Key} ({g.Count()})", g.Count());
            VendorFilters.Add(item);
            Brands.Add(g.Key);
        }

        if (unclassifiedCount > 0)
        {
            var unclassifiedItem = new VendorFilterItem("UNSPECIFIED", $"{UncategorizedLabel} ({unclassifiedCount})", unclassifiedCount);
            VendorFilters.Add(unclassifiedItem);
            Brands.Add(UncategorizedLabel);
        }

        if (SelectedVendorFilter == null || !VendorFilters.Any(f => f.Key == SelectedVendorFilter.Key))
        {
            SelectedVendorFilter = allItem;
        }

        ApplyFilter();
    }

    public void OpenAddAccountForApp(string appId)
    {
        SelectedAppForAccount = AvailableApps.FirstOrDefault(a => a.Id == appId) ?? AvailableApps.FirstOrDefault();
        NewAccountEmail = string.Empty;
        NewAccountUsername = string.Empty;
        NewAccountPassword = string.Empty;
        NewAccountTotp = string.Empty;
        NewAccountNotes = string.Empty;
        ShowAddAccountModal = true;
    }

    public void OpenAddLicenseForApp(string appId)
    {
        SelectedAppForLicense = AvailableApps.FirstOrDefault(a => a.Id == appId) ?? AvailableApps.FirstOrDefault();
        NewLicenseType = "Retail";
        NewLicenseSerial = string.Empty;
        NewLicenseActivationCode = string.Empty;
        NewLicenseEmail = string.Empty;
        NewLicenseEmailReq = EmailRequirement.NotRequired;
        NewLicenseVersion = string.Empty;
        NewLicenseNotes = string.Empty;
        ShowAddLicenseModal = true;
    }

    private void OpenAddAccountModalAction()
    {
        if (AvailableApps.Count == 0)
        {
            _navigateToDetail(null);
            return;
        }
        SelectedAppForAccount = AvailableApps.FirstOrDefault();
        NewAccountEmail = string.Empty;
        NewAccountUsername = string.Empty;
        NewAccountPassword = string.Empty;
        NewAccountTotp = string.Empty;
        NewAccountNotes = string.Empty;
        ShowAddAccountModal = true;
    }

    private void OpenAddLicenseModalAction()
    {
        if (AvailableApps.Count == 0)
        {
            _navigateToDetail(null);
            return;
        }
        SelectedAppForLicense = AvailableApps.FirstOrDefault();
        NewLicenseType = "Retail";
        NewLicenseSerial = string.Empty;
        NewLicenseActivationCode = string.Empty;
        NewLicenseEmail = string.Empty;
        NewLicenseEmailReq = EmailRequirement.NotRequired;
        NewLicenseVersion = string.Empty;
        NewLicenseNotes = string.Empty;
        ShowAddLicenseModal = true;
    }

    private async Task ConfirmModalAccountAsync()
    {
        if (_vaultService == null || SelectedAppForAccount == null) return;
        var now = DateTimeOffset.UtcNow;
        var acc = new AppAccount(
            Guid.NewGuid().ToString("N"),
            SelectedAppForAccount.Id,
            string.IsNullOrWhiteSpace(NewAccountLabel) ? "حساب مستخدم" : NewAccountLabel,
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
        ShowAddAccountModal = false;
        await LoadAsync();
        var targetApp = _allApps.FirstOrDefault(a => a.Id == SelectedAppForAccount.Id);
        if (targetApp != null) targetApp.IsExpanded = true;
    }

    private async Task ConfirmModalLicenseAsync()
    {
        if (_vaultService == null || SelectedAppForLicense == null) return;
        var now = DateTimeOffset.UtcNow;
        var req = !string.IsNullOrWhiteSpace(NewLicenseEmail)
            ? (NewLicenseEmailReq == EmailRequirement.AnyEmail ? EmailRequirement.AnyEmail : EmailRequirement.Specific)
            : NewLicenseEmailReq;
        var lic = new LicenseEntry(
            Guid.NewGuid().ToString("N"),
            SelectedAppForLicense.Id,
            NewLicenseSerial,
            NewLicenseActivationCode,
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
        ShowAddLicenseModal = false;
        await LoadAsync();
        var targetApp = _allApps.FirstOrDefault(a => a.Id == SelectedAppForLicense.Id);
        if (targetApp != null) targetApp.IsExpanded = true;
    }

    private void ApplyFilter()
    {
        var query = _searchText?.Trim() ?? string.Empty;
        var filtered = _allApps.Where(a => !a.IsLicenseOnlyApp);

        if (!string.IsNullOrEmpty(query))
        {
            filtered = filtered.Where(a =>
                (a.DisplayName != null && a.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                (a.Description != null && a.Description.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                a.Accounts.Any(acc => (acc.Email != null && acc.Email.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                                     (acc.Username != null && acc.Username.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                                     (acc.Notes != null && acc.Notes.Contains(query, StringComparison.OrdinalIgnoreCase))) ||
                a.Licenses.Any(lic => (lic.SerialPlain != null && lic.SerialPlain.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                                     (lic.ActivationCodePlain != null && lic.ActivationCodePlain.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                                     (lic.RegisteredEmail != null && lic.RegisteredEmail.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                                     (lic.Notes != null && lic.Notes.Contains(query, StringComparison.OrdinalIgnoreCase))));

            // Auto-expand matching apps on search
            foreach (var app in filtered)
            {
                app.IsExpanded = true;
            }
        }

        var filterKey = SelectedVendorFilter?.Key ?? "ALL";
        if (!string.Equals(filterKey, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(filterKey, "UNSPECIFIED", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(a => string.IsNullOrWhiteSpace(a.Vendor));
            }
            else
            {
                filtered = filtered.Where(a => string.Equals(a.Vendor, filterKey, StringComparison.OrdinalIgnoreCase));
            }
        }

        var filteredList = filtered.ToList();
        Items.ReplaceRange(filteredList);

        // Group into VendorGroupViewModel
        var groups = filteredList
            .GroupBy(a => string.IsNullOrWhiteSpace(a.Vendor) ? UncategorizedLabel : a.Vendor.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key == UncategorizedLabel ? "zzz" : g.Key)
            .Select(g => {
                var group = new VendorGroupViewModel(g.Key, g);
                if (!string.IsNullOrEmpty(query)) group.IsExpanded = true;
                return group;
            })
            .ToList();

        VendorGroups.ReplaceRange(groups);
        OnPropertyChanged(nameof(HasItems));
    }

    public override void ClearSensitiveData()
    {
        NewAccountPassword = string.Empty;
        NewAccountTotp = string.Empty;
        NewLicenseSerial = string.Empty;
        NewLicenseActivationCode = string.Empty;
        foreach (var a in _allApps) a.ClearSensitiveData();
    }
}
