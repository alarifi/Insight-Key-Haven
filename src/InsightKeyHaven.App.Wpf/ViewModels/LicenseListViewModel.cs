using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.ImportExport;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class BrandLicenseGroupViewModel : ViewModelBase
{
    public string BrandName { get; }
    public string Subtitle => Services.LocalizationService.T(
        $"{Programs.Count} {(Programs.Count == 1 ? "app" : "apps")}",
        $"{Programs.Count} {(Programs.Count == 1 ? "برنامج" : (Programs.Count >= 3 && Programs.Count <= 10 ? "برامج" : "برنامج"))}");
    public string BrandIconUri => LocalIconService.GetVendorIconUri(BrandName);
    public ImageSource? BrandIconSource => LocalIconService.GetCachedImage(BrandIconUri, 48);

    public string? CustomIconPath => LocalIconService.Default.GetBrandIconPath(BrandName);
    public ImageSource? CustomIconSource => !string.IsNullOrEmpty(CustomIconPath) ? LocalIconService.GetCachedImage(CustomIconPath, 64) : null;
    public bool HasCustomIcon => CustomIconSource != null;

    public void RefreshIcon()
    {
        OnPropertyChanged(nameof(CustomIconPath));
        OnPropertyChanged(nameof(CustomIconSource));
        OnPropertyChanged(nameof(HasCustomIcon));
    }

    public string BadgeText { get; }
    public string BadgeBgColor { get; }
    public string BadgeTextColor { get; }
    public ObservableCollection<ProgramLicenseGroupViewModel> Programs { get; } = new();
    public List<ProgramLicenseGroupViewModel> AllPrograms { get; } = new();

    private bool _isExpanded = true;
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public ICommand ToggleExpandCommand { get; }
    public ICommand ChangeIconCommand { get; }
    public ICommand RemoveIconCommand { get; }

    public BrandLicenseGroupViewModel(string brandName, IEnumerable<ProgramLicenseGroupViewModel>? programs = null)
    {
        BrandName = string.IsNullOrWhiteSpace(brandName) ? Services.LocalizationService.T("Uncategorized", "غير مصنف") : brandName.Trim();
        BadgeText = GetBadgeText(BrandName);
        BadgeBgColor = GetBadgeBgColor(BrandName);
        BadgeTextColor = "#FFFFFF";

        if (programs != null)
        {
            foreach (var p in programs)
            {
                Programs.Add(p);
                AllPrograms.Add(p);
            }
        }
        ToggleExpandCommand = new RelayCommand(() => IsExpanded = !IsExpanded);

        ChangeIconCommand = new AsyncRelayCommand(async ct =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = $"اختيار أيقونة للعلامة: {BrandName}",
                Filter = "ملفات الصور والأيقونات (*.png;*.ico;*.jpg;*.jpeg;*.webp)|*.png;*.ico;*.jpg;*.jpeg;*.webp|PNG (*.png)|*.png|Icon (*.ico)|*.ico|JPEG (*.jpg;*.jpeg)|*.jpg;*.jpeg|WebP (*.webp)|*.webp|All Files (*.*)|*.*",
                CheckFileExists = true
            };
            if (dlg.ShowDialog() == true)
            {
                await LocalIconService.Default.SetBrandCustomIconFromFileAsync(BrandName, dlg.FileName, ct);
                RefreshIcon();
            }
        });

        RemoveIconCommand = new RelayCommand(() =>
        {
            LocalIconService.Default.RemoveBrandCustomIcon(BrandName);
            RefreshIcon();
        });
    }

    private static string GetBadgeText(string name)
    {
        if (name == "غير مصنف") return "📦";
        if (name.StartsWith("Adobe", StringComparison.OrdinalIgnoreCase)) return "A";
        if (name.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)) return "MS";
        if (name.StartsWith("Aiseesoft", StringComparison.OrdinalIgnoreCase)) return "Ai";
        if (name.StartsWith("SoftOrbits", StringComparison.OrdinalIgnoreCase)) return "SO";
        if (name.StartsWith("EaseUS", StringComparison.OrdinalIgnoreCase)) return "EU";
        if (name.StartsWith("ASCOMP", StringComparison.OrdinalIgnoreCase)) return "AC";
        if (name.StartsWith("4Easysoft", StringComparison.OrdinalIgnoreCase)) return "4E";
        if (name.StartsWith("JetBrains", StringComparison.OrdinalIgnoreCase)) return "JB";
        return name.Length >= 2 ? name[..2].ToUpperInvariant() : name.ToUpperInvariant();
    }

    private static string GetBadgeBgColor(string name)
    {
        if (name == "غير مصنف") return "#1E293B";
        if (name.StartsWith("Adobe", StringComparison.OrdinalIgnoreCase)) return "#E11D48";
        if (name.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)) return "#0284C7";
        if (name.StartsWith("Aiseesoft", StringComparison.OrdinalIgnoreCase)) return "#3B82F6";
        if (name.StartsWith("SoftOrbits", StringComparison.OrdinalIgnoreCase)) return "#6366F1";
        if (name.StartsWith("EaseUS", StringComparison.OrdinalIgnoreCase)) return "#0EA5E9";
        if (name.StartsWith("ASCOMP", StringComparison.OrdinalIgnoreCase)) return "#F59E0B";
        if (name.StartsWith("4Easysoft", StringComparison.OrdinalIgnoreCase)) return "#10B981";
        return "#2563EB";
    }
}

public class ProgramLicenseGroupViewModel : ViewModelBase
{
    private AppRecord _app;
    public AppRecord App => _app;
    public string Id => _app.Id;

    public static string NormalizeDisplayProgramName(string? rawName, string? brandName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return string.Empty;
        if (string.IsNullOrWhiteSpace(brandName) || brandName.Equals("غير مصنف", StringComparison.OrdinalIgnoreCase))
            return rawName.Trim();

        string trimmedName = rawName.Trim();
        string brand = brandName.Trim();

        if (trimmedName.Equals(brand, StringComparison.OrdinalIgnoreCase))
            return trimmedName;

        // Prefix check (e.g. "Aiseesoft FoneTrans" -> "FoneTrans")
        if (trimmedName.StartsWith(brand, StringComparison.OrdinalIgnoreCase))
        {
            string remainder = trimmedName.Substring(brand.Length).Trim();
            remainder = remainder.TrimStart('-', ':', '–', '—', '_', '|', '/', ' ').Trim();
            if (!string.IsNullOrWhiteSpace(remainder) && remainder.Length >= 2)
            {
                return remainder;
            }
        }

        // Suffix check (e.g. "4K Converter Aiseesoft" -> "4K Converter")
        if (trimmedName.EndsWith(brand, StringComparison.OrdinalIgnoreCase))
        {
            string remainder = trimmedName.Substring(0, trimmedName.Length - brand.Length).Trim();
            remainder = remainder.TrimEnd('-', ':', '–', '—', '_', '|', '/', ' ').Trim();
            if (!string.IsNullOrWhiteSpace(remainder) && remainder.Length >= 2)
            {
                return remainder;
            }
        }

        return trimmedName;
    }

    public string ProgramName => NormalizeDisplayProgramName(_app.Name, BrandName);
    public string RawProgramName => _app.Name;

    public string? CustomIconPath => !string.IsNullOrEmpty(_app.IconKey) ? LocalIconService.Default.ResolveIconFilePath(_app.IconKey) : null;
    public ImageSource? CustomIconSource => !string.IsNullOrEmpty(CustomIconPath) ? LocalIconService.GetCachedImage(CustomIconPath, 64) : null;
    public bool HasCustomIcon => CustomIconSource != null;

    public void RefreshIcon()
    {
        OnPropertyChanged(nameof(CustomIconPath));
        OnPropertyChanged(nameof(CustomIconSource));
        OnPropertyChanged(nameof(HasCustomIcon));
    }

    private string _brandName;
    public string BrandName
    {
        get => _brandName;
        set
        {
            if (SetProperty(ref _brandName, value))
            {
                OnPropertyChanged(nameof(ProgramName));
                OnPropertyChanged(nameof(AppIconUri));
                OnPropertyChanged(nameof(AppIconSource));
                RefreshIcon();
            }
        }
    }

    public string Description { get; }
    public string AppBadgeText { get; }
    public string AppBadgeBgColor { get; }
    public string AppBadgeBorderColor { get; }
    public string AppBadgeTextColor { get; }
    public string AppIconUri => LocalIconService.GetVendorIconUri(BrandName);
    public ImageSource? AppIconSource => LocalIconService.GetCachedImage(AppIconUri, 48);

    public List<LicenseEntry> RawLicenses { get; } = new();

    public int KeyCount => RawLicenses.Count;
    public string KeyCountLabel => Services.LocalizationService.T(
        $"{RawLicenses.Count} {(RawLicenses.Count == 1 ? "key" : "keys")}",
        $"{RawLicenses.Count} {(RawLicenses.Count == 1 ? "مفتاح" : (RawLicenses.Count >= 3 && RawLicenses.Count <= 10 ? "مفاتيح" : "مفتاح"))}");

    // Lazy loaded collection of ViewModels (materialized on demand when IsExpanded = true)
    public ObservableCollection<KeyRowViewModel> Keys { get; } = new();

    private readonly ClipboardService? _clipboard;
    private readonly Action<KeyRowViewModel>? _onEditKey;
    private readonly Func<KeyRowViewModel, Task>? _onDeleteKey;
    private readonly Func<AppRecord, Task>? _onSaveApp;

    private bool _isExpanded;
    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (SetProperty(ref _isExpanded, value))
            {
                if (value)
                {
                    EnsureKeysLoaded();
                }
            }
        }
    }

    public ICommand ToggleExpandCommand { get; }
    public ICommand EditProgramCommand { get; }
    public ICommand DeleteProgramCommand { get; }
    public ICommand AddKeyCommand { get; }
    public ICommand ChangeBrandCommand { get; }
    public ICommand ChangeIconCommand { get; }
    public ICommand RemoveIconCommand { get; }

    public ProgramLicenseGroupViewModel(
        AppRecord app,
        string brandName,
        string? description = null,
        IEnumerable<LicenseEntry>? licenses = null,
        Action<string?>? onEdit = null,
        Func<string, Task>? onDelete = null,
        Action<string>? onAddKey = null,
        Action<ProgramLicenseGroupViewModel>? onChangeBrand = null,
        ClipboardService? clipboard = null,
        Action<KeyRowViewModel>? onEditKey = null,
        Func<KeyRowViewModel, Task>? onDeleteKey = null,
        Func<AppRecord, Task>? onSaveApp = null)
    {
        _app = app;
        _brandName = string.IsNullOrWhiteSpace(brandName) ? Services.LocalizationService.T("Uncategorized", "غير مصنف") : brandName.Trim();
        _clipboard = clipboard;
        _onEditKey = onEditKey;
        _onDeleteKey = onDeleteKey;
        _onSaveApp = onSaveApp;

        string name = app.Name;
        var rawDesc = !string.IsNullOrWhiteSpace(description) ? description : (app.Category ?? Services.LocalizationService.T("Desktop Software", "برنامج مكتبي"));
        Description = string.Equals(rawDesc.Trim(), "مستورد", StringComparison.Ordinal)
            ? Services.LocalizationService.T("Imported", "مستورد")
            : rawDesc;

        AppBadgeText = GetAppBadge(name);
        (AppBadgeBgColor, AppBadgeBorderColor, AppBadgeTextColor) = GetAppBadgeColors(name);

        if (licenses != null)
        {
            RawLicenses.AddRange(licenses);
        }

        ToggleExpandCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
        EditProgramCommand = new RelayCommand(() => onEdit?.Invoke(Id));
        DeleteProgramCommand = new AsyncRelayCommand(async _ =>
        {
            if (onDelete != null) await onDelete(Id);
        });
        AddKeyCommand = new RelayCommand(() => onAddKey?.Invoke(Id));
        ChangeBrandCommand = new RelayCommand(() => onChangeBrand?.Invoke(this));

        ChangeIconCommand = new AsyncRelayCommand(async ct =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = $"اختيار أيقونة للبرنامج: {ProgramName}",
                Filter = "ملفات الصور والأيقونات (*.png;*.ico;*.jpg;*.jpeg;*.webp)|*.png;*.ico;*.jpg;*.jpeg;*.webp|PNG (*.png)|*.png|Icon (*.ico)|*.ico|JPEG (*.jpg;*.jpeg)|*.jpg;*.jpeg|WebP (*.webp)|*.webp|All Files (*.*)|*.*",
                CheckFileExists = true
            };
            if (dlg.ShowDialog() == true)
            {
                string iconKey = await LocalIconService.Default.SaveCustomIconFromFileAsync(dlg.FileName, ct);
                _app = _app with { IconKey = iconKey, UpdatedAt = DateTimeOffset.UtcNow };
                if (_onSaveApp != null) await _onSaveApp(_app);
                RefreshIcon();
            }
        });

        RemoveIconCommand = new AsyncRelayCommand(async _ =>
        {
            _app = _app with { IconKey = null, UpdatedAt = DateTimeOffset.UtcNow };
            if (_onSaveApp != null) await _onSaveApp(_app);
            RefreshIcon();
        });
    }

    public void UpdateAppRecord(AppRecord updatedApp, string newBrand)
    {
        _app = updatedApp;
        BrandName = newBrand;
        OnPropertyChanged(nameof(App));
        OnPropertyChanged(nameof(RawProgramName));
        OnPropertyChanged(nameof(ProgramName));
        RefreshIcon();
    }

    public void AddRawLicense(LicenseEntry license)
    {
        RawLicenses.Add(license);
        OnPropertyChanged(nameof(KeyCount));
        OnPropertyChanged(nameof(KeyCountLabel));

        if (IsExpanded)
        {
            int idx = Keys.Count + 1;
            Keys.Add(new KeyRowViewModel(license, idx, _clipboard, _onEditKey, _onDeleteKey));
        }
    }

    public void RemoveRawLicense(string licenseId)
    {
        RawLicenses.RemoveAll(l => l.Id == licenseId);
        OnPropertyChanged(nameof(KeyCount));
        OnPropertyChanged(nameof(KeyCountLabel));

        if (IsExpanded)
        {
            var match = Keys.FirstOrDefault(k => k.Id == licenseId);
            if (match != null) Keys.Remove(match);
            for (int i = 0; i < Keys.Count; i++) Keys[i].RowIndex = i + 1;
        }
    }

    public void EnsureKeysLoaded()
    {
        if (Keys.Count == RawLicenses.Count) return;

        Keys.Clear();
        int idx = 1;
        foreach (var lic in RawLicenses)
        {
            Keys.Add(new KeyRowViewModel(lic, idx++, _clipboard, _onEditKey, _onDeleteKey));
        }
    }

    private static string GetAppBadge(string name)
    {
        if (name.Contains("Photoshop", StringComparison.OrdinalIgnoreCase)) return "Ps";
        if (name.Contains("Illustrator", StringComparison.OrdinalIgnoreCase)) return "Ai";
        if (name.Contains("Acrobat", StringComparison.OrdinalIgnoreCase) || name.Contains("PDF", StringComparison.OrdinalIgnoreCase)) return "📄";
        if (name.Contains("Office", StringComparison.OrdinalIgnoreCase)) return "Of";
        if (name.Contains("Windows", StringComparison.OrdinalIgnoreCase)) return "Win";
        if (name.Contains("Visual Studio", StringComparison.OrdinalIgnoreCase)) return "VS";
        return name.Length >= 2 ? name[..2].ToUpperInvariant() : name.ToUpperInvariant();
    }

    private static (string Bg, string Border, string Text) GetAppBadgeColors(string name)
    {
        if (name.Contains("Photoshop", StringComparison.OrdinalIgnoreCase)) return ("#001E36", "#00A8FF", "#00A8FF");
        if (name.Contains("Illustrator", StringComparison.OrdinalIgnoreCase)) return ("#330000", "#FF7C00", "#FF9A00");
        if (name.Contains("Acrobat", StringComparison.OrdinalIgnoreCase) || name.Contains("PDF", StringComparison.OrdinalIgnoreCase)) return ("#3F0C10", "#EF4444", "#EF4444");
        if (name.Contains("Office", StringComparison.OrdinalIgnoreCase)) return ("#3B1400", "#F97316", "#FB923C");
        if (name.Contains("Windows", StringComparison.OrdinalIgnoreCase)) return ("#0C2550", "#38BDF8", "#38BDF8");
        return ("#13254E", "#2563EB", "#93C5FD");
    }
}

public class KeyRowViewModel : ViewModelBase
{
    private static readonly HashSet<string> KnownChannels = new(StringComparer.OrdinalIgnoreCase)
    {
        "Retail", "Giveaway", "OEM", "Volume", "VL", "Trial", "Subscription", "Free", "Commercial", "Personal"
    };

    private static readonly HashSet<string> KnownKeyTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Serial", "Product Key", "Activation Code", "License Key", "Registration Code", "Other Key"
    };

    private readonly LicenseEntry? _license;
    private readonly ClipboardService? _clipboard;

    public string Id => _license?.Id ?? Guid.NewGuid().ToString("N");
    public int RowIndex { get; set; } = 1;

    public string KeyType { get; }
    public string LicenseChannel { get; }

    public string KeyPlain => !string.IsNullOrWhiteSpace(_license?.Serial) ? _license.Serial : (_license?.ActivationCode ?? string.Empty);

    public string KeyMasked
    {
        get
        {
            var p = KeyPlain;
            if (string.IsNullOrWhiteSpace(p)) return "—";
            if (p.Length <= 8) return "••••••••";
            return $"{p[..4]}-••••-••••-{p[^4..]}";
        }
    }

    private bool _isRevealed;
    public bool IsRevealed
    {
        get => _isRevealed;
        set => SetProperty(ref _isRevealed, value);
    }

    public string DisplayKey => IsRevealed ? KeyPlain : KeyMasked;

    public string RegisteredEmailDisplay
    {
        get
        {
            if (_license != null)
            {
                if (_license.EmailRequirement == EmailRequirement.AnyEmail) return Services.LocalizationService.T("Any Email", "أي بريد");
                if (_license.EmailRequirement == EmailRequirement.NotRequired && string.IsNullOrWhiteSpace(_license.RegisteredEmail)) return Services.LocalizationService.T("Not Required", "غير مطلوب");
                if (!string.IsNullOrWhiteSpace(_license.RegisteredEmail)) return _license.RegisteredEmail;
                return Services.LocalizationService.T("Not Required", "غير مطلوب");
            }
            return Services.LocalizationService.T("Not Required", "غير مطلوب");
        }
    }

    public string Version => !string.IsNullOrWhiteSpace(_license?.Version)
        ? _license.Version
        : (!string.IsNullOrWhiteSpace(_license?.Edition) ? _license.Edition : "—");

    public string StatusBadgeText
    {
        get
        {
            if (_license == null) return Services.LocalizationService.T("Active", "نشط");
            return _license.Status switch
            {
                LicenseStatus.Available => Services.LocalizationService.T("Active", "نشط"),
                LicenseStatus.Assigned => Services.LocalizationService.T("Active", "نشط"),
                LicenseStatus.Used => Services.LocalizationService.T("Used", "مستخدم"),
                LicenseStatus.Expired => Services.LocalizationService.T("Expired", "منتهي"),
                LicenseStatus.Revoked => Services.LocalizationService.T("Revoked", "ملغى"),
                _ => Services.LocalizationService.T("Active", "نشط")
            };
        }
    }

    public string StatusBadgeBgColor => (_license?.Status) switch
    {
        LicenseStatus.Expired => "#4C0519",
        LicenseStatus.Used => "#451A03",
        LicenseStatus.Revoked => "#1E293B",
        _ => "#064E3B"
    };

    public string StatusBadgeBorderColor => StatusBadgeText switch
    {
        "نشط" => "#059669",
        "منتهي" => "#E11D48",
        "مستخدم" => "#D97706",
        "ملغى" => "#475569",
        _ => "#059669"
    };

    public string StatusBadgeTextColor => StatusBadgeText switch
    {
        "نشط" => "#34D399",
        "منتهي" => "#FB7185",
        "مستخدم" => "#FBBF24",
        "ملغى" => "#94A3B8",
        _ => "#34D399"
    };

    public string StatusDotColor => StatusBadgeText switch
    {
        "نشط" => "#10B981",
        "منتهي" => "#F43F5E",
        "مستخدم" => "#F59E0B",
        "ملغى" => "#64748B",
        _ => "#10B981"
    };

    public bool IsActiveStatus => StatusBadgeText == "نشط";

    public string AddedDateFormatted
    {
        get
        {
            var dt = _license?.CreatedAt ?? DateTimeOffset.UtcNow;
            return dt.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
        }
    }

    public string Notes => _license?.Notes ?? string.Empty;

    public ICommand RevealKeyCommand { get; }
    public ICommand CopyKeyCommand { get; }
    public ICommand EditKeyCommand { get; }
    public ICommand DeleteKeyCommand { get; }

    public KeyRowViewModel(
        LicenseEntry? license,
        int rowIndex,
        ClipboardService? clipboard,
        Action<KeyRowViewModel>? onEdit = null,
        Func<KeyRowViewModel, Task>? onDelete = null)
    {
        _license = license;
        _clipboard = clipboard;
        RowIndex = rowIndex;

        (KeyType, LicenseChannel) = ResolveTypes(license);

        RevealKeyCommand = new RelayCommand(() =>
        {
            IsRevealed = !IsRevealed;
            OnPropertyChanged(nameof(DisplayKey));
        });

        CopyKeyCommand = new RelayCommand(() =>
        {
            if (!string.IsNullOrWhiteSpace(KeyPlain))
            {
                _clipboard?.CopySecure(KeyPlain, 30);
            }
        });

        EditKeyCommand = new RelayCommand(() => onEdit?.Invoke(this));
        DeleteKeyCommand = new AsyncRelayCommand(async _ =>
        {
            if (onDelete != null) await onDelete(this);
        });
    }

    public static (string KeyType, string LicenseChannel) ResolveTypes(LicenseEntry? license)
    {
        if (license == null) return ("Serial", "Retail");

        string rawType = license.LicenseType?.Trim() ?? string.Empty;
        string explicitKeyType = license.KeyType?.Trim() ?? string.Empty;

        string resolvedKeyType;
        string resolvedChannel;

        if (!string.IsNullOrEmpty(explicitKeyType))
        {
            resolvedKeyType = explicitKeyType;
            resolvedChannel = !string.IsNullOrEmpty(rawType) ? rawType : (license.Edition ?? "Retail");
        }
        else if (KnownChannels.Contains(rawType))
        {
            resolvedChannel = rawType;
            if (!string.IsNullOrWhiteSpace(license.Serial))
                resolvedKeyType = "Serial";
            else if (!string.IsNullOrWhiteSpace(license.ActivationCode))
                resolvedKeyType = "Activation Code";
            else
                resolvedKeyType = "Product Key";
        }
        else if (KnownKeyTypes.Contains(rawType))
        {
            resolvedKeyType = rawType;
            resolvedChannel = !string.IsNullOrWhiteSpace(license.Edition) ? license.Edition : "Retail";
        }
        else if (!string.IsNullOrWhiteSpace(rawType))
        {
            resolvedKeyType = rawType;
            resolvedChannel = "Retail";
        }
        else
        {
            resolvedKeyType = !string.IsNullOrWhiteSpace(license.Serial) ? "Serial" : "Product Key";
            resolvedChannel = "Retail";
        }

        return (resolvedKeyType, resolvedChannel);
    }

    public override void ClearSensitiveData()
    {
        IsRevealed = false;
        OnPropertyChanged(nameof(DisplayKey));
    }
}

public class LicenseListViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;
    private readonly Action<string?> _navigateToAppDetail;
    private readonly ClipboardService? _clipboard;

    private readonly List<AppRecord> _allApps = new();
    private readonly Dictionary<string, List<LicenseEntry>> _licensesByApp = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ProgramLicenseGroupViewModel> _allProgramGroups = new();

    private readonly DispatcherTimer _debounceTimer;
    private int _searchRequestId;

    public ObservableRangeCollection<BrandLicenseGroupViewModel> BrandGroups { get; } = new();
    public ObservableCollection<string> Brands { get; } = new();
    public ObservableCollection<string> Programs { get; } = new();
    public ObservableCollection<string> AvailableBrands { get; } = new();
    public ObservableCollection<AppRecord> AvailableApps { get; } = new();
    public ObservableCollection<AppRecord> AvailableProgramsForKey { get; } = new();

    public bool HasItems => BrandGroups.Count > 0;

    private bool _isLoading;
    public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                OnPropertyChanged(nameof(HasSearchText));
                _debounceTimer.Stop();
                _debounceTimer.Start();
            }
        }
    }
    public bool HasSearchText => !string.IsNullOrWhiteSpace(_searchText);

    private static string AllBrandsLabel => Services.LocalizationService.T("All Brands", "كل العلامات");
    private static string AllProgramsLabel => Services.LocalizationService.T("All Software", "كل البرامج");
    private string _selectedBrand = AllBrandsLabel;
    public string SelectedBrand
    {
        get => _selectedBrand;
        set
        {
            if (SetProperty(ref _selectedBrand, value))
            {
                UpdateProgramsFilterOptions();
                TriggerBackgroundFilter();
            }
        }
    }

    private string _selectedProgram = AllProgramsLabel;
    public string SelectedProgram
    {
        get => _selectedProgram;
        set
        {
            if (SetProperty(ref _selectedProgram, value))
            {
                TriggerBackgroundFilter();
            }
        }
    }

    private string _filterStatus = "ALL";
    public string FilterStatus
    {
        get => _filterStatus;
        set
        {
            if (SetProperty(ref _filterStatus, value))
            {
                OnPropertyChanged(nameof(IsAllFilterSelected));
                OnPropertyChanged(nameof(IsActiveFilterSelected));
                TriggerBackgroundFilter();
            }
        }
    }

    public bool IsAllFilterSelected => FilterStatus == "ALL";
    public bool IsActiveFilterSelected => FilterStatus == "ACTIVE";

    // Modals
    private bool _showAddKeyModal;
    public bool ShowAddKeyModal { get => _showAddKeyModal; set => SetProperty(ref _showAddKeyModal, value); }

    private bool _showAddProgramModal;
    public bool ShowAddProgramModal { get => _showAddProgramModal; set => SetProperty(ref _showAddProgramModal, value); }

    private bool _showAddBrandModal;
    public bool ShowAddBrandModal { get => _showAddBrandModal; set => SetProperty(ref _showAddBrandModal, value); }

    private bool _showChangeBrandModal;
    public bool ShowChangeBrandModal { get => _showChangeBrandModal; set => SetProperty(ref _showChangeBrandModal, value); }

    // Change Brand Form
    private ProgramLicenseGroupViewModel? _targetProgramForBrandChange;
    public ProgramLicenseGroupViewModel? TargetProgramForBrandChange { get => _targetProgramForBrandChange; set => SetProperty(ref _targetProgramForBrandChange, value); }
    private string _selectedNewBrand = "غير مصنف";
    public string SelectedNewBrand { get => _selectedNewBrand; set => SetProperty(ref _selectedNewBrand, value); }
    private string _customNewBrandName = string.Empty;
    public string CustomNewBrandName { get => _customNewBrandName; set => SetProperty(ref _customNewBrandName, value); }

    // Add Key Form
    private string _selectedBrandForKey = string.Empty;
    public string SelectedBrandForKey
    {
        get => _selectedBrandForKey;
        set
        {
            if (SetProperty(ref _selectedBrandForKey, value))
            {
                UpdateAvailableProgramsForKey();
            }
        }
    }

    private AppRecord? _selectedAppForKey;
    public AppRecord? SelectedAppForKey { get => _selectedAppForKey; set => SetProperty(ref _selectedAppForKey, value); }
    public string NewKeyType { get; set; } = "Serial";
    public string NewKeyLicenseType { get; set; } = "Retail";
    public string NewKeySerial { get; set; } = string.Empty;
    public string NewKeyActivationCode { get; set; } = string.Empty;
    public string NewKeyEmailOption { get; set; } = "غير مطلوب";
    public string NewKeyEmail { get; set; } = string.Empty;
    public LicenseStatus NewKeyStatus { get; set; } = LicenseStatus.Available;
    public string NewKeyVersion { get; set; } = string.Empty;
    public string NewKeyNotes { get; set; } = string.Empty;

    // Add Program Form
    public string NewProgramName { get; set; } = string.Empty;
    public string NewProgramBrand { get; set; } = string.Empty;
    public string NewProgramCategory { get; set; } = "برنامج مكتبي";
    public string NewProgramDescription { get; set; } = string.Empty;
    private string? _newProgramIconPath;
    public string? NewProgramIconPath { get => _newProgramIconPath; set { if (SetProperty(ref _newProgramIconPath, value)) OnPropertyChanged(nameof(NewProgramIconSource)); } }
    public ImageSource? NewProgramIconSource => !string.IsNullOrEmpty(_newProgramIconPath) ? LocalIconService.GetCachedImage(_newProgramIconPath, 48) : null;
    public ICommand PickProgramIconCommand { get; }
    public ICommand RemoveProgramIconCommand { get; }

    // Add Brand Form
    public string NewBrandName { get; set; } = string.Empty;
    public string NewBrandNotes { get; set; } = string.Empty;
    private string? _newBrandIconPath;
    public string? NewBrandIconPath { get => _newBrandIconPath; set { if (SetProperty(ref _newBrandIconPath, value)) OnPropertyChanged(nameof(NewBrandIconSource)); } }
    public ImageSource? NewBrandIconSource => !string.IsNullOrEmpty(_newBrandIconPath) ? LocalIconService.GetCachedImage(_newBrandIconPath, 48) : null;
    public ICommand PickBrandIconCommand { get; }
    public ICommand RemoveBrandIconCommand { get; }

    // Commands
    public ICommand AddKeyCommand { get; }
    public ICommand AddProgramCommand { get; }
    public ICommand AddBrandCommand { get; }
    public ICommand SetFilterAllCommand { get; }
    public ICommand SetFilterActiveCommand { get; }
    public ICommand ClearSearchCommand { get; }

    public ICommand OpenAddKeyCommand { get; }
    public ICommand ConfirmAddKeyCommand { get; }
    public ICommand CancelAddKeyCommand { get; }

    public ICommand OpenAddProgramCommand { get; }
    public ICommand ConfirmAddProgramCommand { get; }
    public ICommand CancelAddProgramCommand { get; }

    public ICommand OpenAddBrandCommand { get; }
    public ICommand ConfirmAddBrandCommand { get; }
    public ICommand CancelAddBrandCommand { get; }

    public ICommand ConfirmChangeBrandCommand { get; }
    public ICommand CancelChangeBrandCommand { get; }

    // Parameterless constructor for screenshot rendering and tests
    public LicenseListViewModel() : this(null, _ => { }, null)
    {
        InitializeSampleData();
    }

    public LicenseListViewModel(VaultService? vaultService, Action<string?> navigateToAppDetail, ClipboardService? clipboard)
    {
        _vaultService = vaultService;
        _navigateToAppDetail = navigateToAppDetail ?? (_ => { });
        _clipboard = clipboard;

        _debounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _debounceTimer.Tick += (s, e) =>
        {
            _debounceTimer.Stop();
            TriggerBackgroundFilter();
        };

        SetFilterAllCommand = new RelayCommand(() => FilterStatus = "ALL");
        SetFilterActiveCommand = new RelayCommand(() => FilterStatus = "ACTIVE");
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);

        AddKeyCommand = new RelayCommand(() => OpenAddKeyModal(null));
        AddProgramCommand = new RelayCommand(OpenAddProgramModalAction);
        AddBrandCommand = new RelayCommand(OpenAddBrandModalAction);

        PickProgramIconCommand = new RelayCommand(() =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "اختيار أيقونة للبرنامج",
                Filter = "ملفات الصور والأيقونات (*.png;*.ico;*.jpg;*.jpeg;*.webp)|*.png;*.ico;*.jpg;*.jpeg;*.webp|PNG (*.png)|*.png|Icon (*.ico)|*.ico|JPEG (*.jpg;*.jpeg)|*.jpg;*.jpeg|WebP (*.webp)|*.webp|All Files (*.*)|*.*",
                CheckFileExists = true
            };
            if (dlg.ShowDialog() == true)
            {
                NewProgramIconPath = dlg.FileName;
            }
        });
        RemoveProgramIconCommand = new RelayCommand(() => NewProgramIconPath = null);

        PickBrandIconCommand = new RelayCommand(() =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "اختيار أيقونة للعلامة التجارية",
                Filter = "ملفات الصور والأيقونات (*.png;*.ico;*.jpg;*.jpeg;*.webp)|*.png;*.ico;*.jpg;*.jpeg;*.webp|PNG (*.png)|*.png|Icon (*.ico)|*.ico|JPEG (*.jpg;*.jpeg)|*.jpg;*.jpeg|WebP (*.webp)|*.webp|All Files (*.*)|*.*",
                CheckFileExists = true
            };
            if (dlg.ShowDialog() == true)
            {
                NewBrandIconPath = dlg.FileName;
            }
        });
        RemoveBrandIconCommand = new RelayCommand(() => NewBrandIconPath = null);

        OpenAddKeyCommand = AddKeyCommand;
        ConfirmAddKeyCommand = new AsyncRelayCommand(ConfirmAddKeyAsync);
        CancelAddKeyCommand = new RelayCommand(() => ShowAddKeyModal = false);

        OpenAddProgramCommand = AddProgramCommand;
        ConfirmAddProgramCommand = new AsyncRelayCommand(ConfirmAddProgramAsync);
        CancelAddProgramCommand = new RelayCommand(() => ShowAddProgramModal = false);

        OpenAddBrandCommand = AddBrandCommand;
        ConfirmAddBrandCommand = new AsyncRelayCommand(ConfirmAddBrandAsync);
        CancelAddBrandCommand = new RelayCommand(() => ShowAddBrandModal = false);

        ConfirmChangeBrandCommand = new AsyncRelayCommand(ConfirmChangeBrandAsync);
        CancelChangeBrandCommand = new RelayCommand(() => ShowChangeBrandModal = false);
    }

    public void NotifyDataChanged()
    {
        _ = LoadAsync();
    }

    private void InitializeSampleData()
    {
        var now = DateTimeOffset.UtcNow;

        var psKey1 = new LicenseEntry("k1", "p1", "XXXX-••••-••••-9K2P", string.Empty, "Retail", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now.AddMonths(-3), null, null, "تفعيل جهاز المكتب", now.AddMonths(-3), now.AddMonths(-3), "user@example.com", EmailRequirement.Specific, "2024", "", "Serial");
        var psKey2 = new LicenseEntry("k2", "p1", "XXXX-••••-••••-L7Q8", string.Empty, "Giveaway", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now.AddMonths(-2), null, null, "ترخيص دائم", now.AddMonths(-2), now.AddMonths(-2), "", EmailRequirement.AnyEmail, "2024", "", "Product Key");
        var psKey3 = new LicenseEntry("k3", "p1", "XXXX-••••-••••-4H9D", string.Empty, "OEM", LicenseStatus.Expired, "", "", "", "", "", 1, 0, 1, now.AddMonths(-6), null, null, "استخدام على جهاز قديم", now.AddMonths(-6), now.AddMonths(-6), "old@example.com", EmailRequirement.Specific, "2023", "", "Activation Code");

        var psApp = new AppRecord("p1", "Photoshop", "Adobe", "PS-2024", "تصميم وجرافيك", "", "", "", "برنامج تحرير ومعالجة الصور", Array.Empty<string>(), false, now, now, null);
        var psGroup = new ProgramLicenseGroupViewModel(psApp, "Adobe", "برنامج تحرير ومعالجة الصور", new[] { psKey1, psKey2, psKey3 }, _navigateToAppDetail, null, null, OpenChangeBrandModal, _clipboard);
        psGroup.IsExpanded = true;

        var aiKey = new LicenseEntry("k4", "p2", "XXXX-••••-••••-8Y4T", string.Empty, "Retail", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now.AddMonths(-1), null, null, "رخصة تصميم إبداعي", now.AddMonths(-1), now.AddMonths(-1), "", EmailRequirement.AnyEmail, "2024", "", "Product Key");
        var aiApp = new AppRecord("p2", "Illustrator", "Adobe", "AI-2024", "تصميم فيكتور", "", "", "", "برنامج الرسم والتصميم الإبداعي", Array.Empty<string>(), false, now, now, null);
        var aiGroup = new ProgramLicenseGroupViewModel(aiApp, "Adobe", "برنامج الرسم والتصميم الإبداعي", new[] { aiKey }, _navigateToAppDetail, null, null, OpenChangeBrandModal, _clipboard) { IsExpanded = false };

        var acKey = new LicenseEntry("k5", "p3", "XXXX-••••-••••-1P5Z", string.Empty, "Subscription", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now.AddMonths(-4), null, null, "رخصة كاملة", now.AddMonths(-4), now.AddMonths(-4), "office@example.com", EmailRequirement.Specific, "Pro DC", "", "License Key");
        var acApp = new AppRecord("p3", "Acrobat", "Adobe", "AC-PRO", "مستندات PDF", "", "", "", "برنامج ملفات PDF والمستندات", Array.Empty<string>(), false, now, now, null);
        var acGroup = new ProgramLicenseGroupViewModel(acApp, "Adobe", "برنامج ملفات PDF والمستندات", new[] { acKey }, _navigateToAppDetail, null, null, OpenChangeBrandModal, _clipboard) { IsExpanded = false };

        var adobeBrand = new BrandLicenseGroupViewModel("Adobe", new[] { psGroup, aiGroup, acGroup }) { IsExpanded = true };

        var msApp1 = new AppRecord("p4", "Office", "Microsoft", "MS-OFFICE", "حزمة إنتاجية", "", "", "", "تطبيقات الإنتاجية والمكتب", Array.Empty<string>(), false, now, now, null);
        var msGroup1 = new ProgramLicenseGroupViewModel(msApp1, "Microsoft", "حزمة وتطبيقات المكتب الإنتاجية", null, _navigateToAppDetail, null, null, OpenChangeBrandModal, _clipboard) { IsExpanded = false };
        var msBrand = new BrandLicenseGroupViewModel("Microsoft", new[] { msGroup1, new ProgramLicenseGroupViewModel(new AppRecord("p5", "Windows", "Microsoft", "", "", "", "", "", "", Array.Empty<string>(), false, now, now, null), "Microsoft", "", null, _navigateToAppDetail, null, null, OpenChangeBrandModal, _clipboard), new ProgramLicenseGroupViewModel(new AppRecord("p6", "Visual Studio", "Microsoft", "", "", "", "", "", "", Array.Empty<string>(), false, now, now, null), "Microsoft", "", null, _navigateToAppDetail, null, null, OpenChangeBrandModal, _clipboard) }) { IsExpanded = false };

        var aiseeBrand = new BrandLicenseGroupViewModel("Aiseesoft", new[] { new ProgramLicenseGroupViewModel(new AppRecord("p7", "Screen Recorder", "Aiseesoft", "", "", "", "", "", "", Array.Empty<string>(), false, now, now, null), "Aiseesoft", "", null, _navigateToAppDetail, null, null, OpenChangeBrandModal, _clipboard), new ProgramLicenseGroupViewModel(new AppRecord("p8", "Video Converter", "Aiseesoft", "", "", "", "", "", "", Array.Empty<string>(), false, now, now, null), "Aiseesoft", "", null, _navigateToAppDetail, null, null, OpenChangeBrandModal, _clipboard) }) { IsExpanded = false };

        var softBrand = new BrandLicenseGroupViewModel("SoftOrbits") { IsExpanded = false };

        var unclassApp = new AppRecord("p9", "برنامج مخصص", "", "", "", "", "", "", "أدوات مساعدة خاصة", Array.Empty<string>(), false, now, now, null);
        var unclassGroup = new ProgramLicenseGroupViewModel(unclassApp, "غير مصنف", "أدوات مساعدة خاصة", null, _navigateToAppDetail, null, null, OpenChangeBrandModal, _clipboard) { IsExpanded = false };
        var unclassBrand = new BrandLicenseGroupViewModel("غير مصنف", new[] { unclassGroup }) { IsExpanded = false };

        BrandGroups.Add(adobeBrand);
        BrandGroups.Add(msBrand);
        BrandGroups.Add(aiseeBrand);
        BrandGroups.Add(softBrand);
        BrandGroups.Add(unclassBrand);

        Brands.Add(AllBrandsLabel);
        Brands.Add("Adobe");
        Brands.Add("Microsoft");
        Brands.Add("Aiseesoft");
        Brands.Add("SoftOrbits");
        Brands.Add("غير مصنف");

        AvailableBrands.Add("غير مصنف");
        AvailableBrands.Add("Adobe");
        AvailableBrands.Add("Microsoft");
        AvailableBrands.Add("Aiseesoft");
        AvailableBrands.Add("SoftOrbits");

        Programs.Add(AllProgramsLabel);
        Programs.Add("Photoshop");
        Programs.Add("Illustrator");
        Programs.Add("Acrobat");
        Programs.Add("Office");
        Programs.Add("Windows");
        Programs.Add("Visual Studio");

        OnPropertyChanged(nameof(HasItems));
    }

    public async Task LoadAsync()
    {
        if (_vaultService == null) return;

        IsLoading = true;
        try
        {
            var apps = await _vaultService.ListAppRecordsAsync();
            var licenses = await _vaultService.ListAllLicensesAsync();

            _allApps.Clear();
            _allApps.AddRange(apps);

            AvailableApps.Clear();
            foreach (var a in apps) AvailableApps.Add(a);

            _licensesByApp.Clear();
            foreach (var lic in licenses)
            {
                if (!_licensesByApp.TryGetValue(lic.ApplicationId, out var list))
                {
                    list = new List<LicenseEntry>();
                    _licensesByApp[lic.ApplicationId] = list;
                }
                list.Add(lic);
            }

            // Build program groups in background
            await Task.Run(() =>
            {
                _allProgramGroups.Clear();

                foreach (var app in _allApps)
                {
                    _licensesByApp.TryGetValue(app.Id, out var appLics);

                    // Infer Brand from Vendor or Product Title Normalizer
                    string brand = ResolveBrand(app);

                    var progVm = new ProgramLicenseGroupViewModel(
                        app,
                        brand,
                        app.Category,
                        appLics,
                        onEdit: id => _navigateToAppDetail(id),
                        onDelete: async id => await DeleteProgramAsync(id),
                        onAddKey: id => OpenAddKeyModal(app),
                        onChangeBrand: vm => OpenChangeBrandModal(vm),
                        clipboard: _clipboard,
                        onEditKey: k => _navigateToAppDetail(app.Id),
                        onDeleteKey: async k => await DeleteKeyAsync(k.Id),
                        onSaveApp: async updated => { if (_vaultService != null) await _vaultService.SaveAppRecordAsync(updated); });

                    _allProgramGroups.Add(progVm);
                }
            });

            // Rebuild filter dropdown options
            RebuildBrandAndProgramFilterOptions();

            // Trigger background filter
            TriggerBackgroundFilter();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static string ResolveBrand(AppRecord app)
    {
        if (!string.IsNullOrWhiteSpace(app.Vendor))
        {
            return app.Vendor.Trim();
        }

        var normalized = ProductTitleNormalizer.Normalize(app.Name);
        if (!string.IsNullOrWhiteSpace(normalized.Vendor))
        {
            return normalized.Vendor;
        }

        return "غير مصنف";
    }

    private void RebuildBrandAndProgramFilterOptions()
    {
        var distinctVendors = _allProgramGroups
            .Select(p => p.BrandName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(v => v == "غير مصنف" ? "zzz" : v)
            .ToList();

        Brands.Clear();
        Brands.Add(AllBrandsLabel);
        foreach (var v in distinctVendors) Brands.Add(v);

        AvailableBrands.Clear();
        AvailableBrands.Add("غير مصنف");
        foreach (var v in distinctVendors.Where(v => v != "غير مصنف")) AvailableBrands.Add(v);

        UpdateProgramsFilterOptions();
    }

    private void UpdateProgramsFilterOptions()
    {
        var query = SelectedBrand;
        IEnumerable<ProgramLicenseGroupViewModel> progs = _allProgramGroups;
        if (!string.IsNullOrWhiteSpace(query) &&
            !string.Equals(query, AllBrandsLabel, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(query, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            progs = progs.Where(p => string.Equals(p.BrandName, query, StringComparison.OrdinalIgnoreCase));
        }

        var distinctProgs = progs
            .Select(p => p.ProgramName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(p => p)
            .ToList();

        Programs.Clear();
        Programs.Add(AllProgramsLabel);
        foreach (var p in distinctProgs) Programs.Add(p);

        if (!Programs.Contains(SelectedProgram))
        {
            SelectedProgram = AllProgramsLabel;
        }
    }

    private void UpdateAvailableProgramsForKey()
    {
        AvailableProgramsForKey.Clear();
        var selectedBrand = SelectedBrandForKey?.Trim() ?? string.Empty;

        var filteredApps = _allApps.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(selectedBrand) && selectedBrand != AllBrandsLabel)
        {
            filteredApps = filteredApps.Where(a => string.Equals(ResolveBrand(a), selectedBrand, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var a in filteredApps)
        {
            AvailableProgramsForKey.Add(a);
        }

        SelectedAppForKey = AvailableProgramsForKey.FirstOrDefault();
    }

    private void TriggerBackgroundFilter()
    {
        int requestId = Interlocked.Increment(ref _searchRequestId);
        string query = _searchText?.Trim() ?? string.Empty;
        string selBrand = SelectedBrand;
        string selProgram = SelectedProgram;
        string status = FilterStatus;

        Task.Run(() =>
        {
            var filtered = (IEnumerable<ProgramLicenseGroupViewModel>)_allProgramGroups;

            // 1. Filter by Brand
            if (!string.IsNullOrWhiteSpace(selBrand) &&
                !string.Equals(selBrand, AllBrandsLabel, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(selBrand, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(p => string.Equals(p.BrandName, selBrand, StringComparison.OrdinalIgnoreCase));
            }

            // 2. Filter by Program
            if (!string.IsNullOrWhiteSpace(selProgram) &&
                !string.Equals(selProgram, AllProgramsLabel, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(selProgram, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(p => string.Equals(p.ProgramName, selProgram, StringComparison.OrdinalIgnoreCase));
            }

            // 3. Filter by Status
            if (status == "ACTIVE")
            {
                filtered = filtered.Where(p => p.RawLicenses.Any(l => l.Status == LicenseStatus.Available || l.Status == LicenseStatus.Assigned));
            }

            // 4. Search Filter
            if (!string.IsNullOrEmpty(query))
            {
                filtered = filtered.Where(p =>
                    p.ProgramName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    p.BrandName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    p.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    p.RawLicenses.Any(l =>
                        (!string.IsNullOrWhiteSpace(l.Serial) && l.Serial.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrWhiteSpace(l.ActivationCode) && l.ActivationCode.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrWhiteSpace(l.RegisteredEmail) && l.RegisteredEmail.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrWhiteSpace(l.LicenseType) && l.LicenseType.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrWhiteSpace(l.Notes) && l.Notes.Contains(query, StringComparison.OrdinalIgnoreCase))));
            }

            var progList = filtered.ToList();
            bool shouldExpandAll = !string.IsNullOrEmpty(query);

            var groups = progList
                .GroupBy(p => p.BrandName, StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g.Key == "غير مصنف" ? "zzz" : g.Key)
                .Select(g =>
                {
                    var group = new BrandLicenseGroupViewModel(g.Key, g);
                    if (shouldExpandAll)
                    {
                        group.IsExpanded = true;
                        foreach (var p in group.Programs)
                        {
                            p.IsExpanded = true;
                        }
                    }
                    return group;
                })
                .ToList();

            if (requestId == _searchRequestId)
            {
                Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    if (requestId == _searchRequestId)
                    {
                        BrandGroups.ReplaceRange(groups);
                        OnPropertyChanged(nameof(HasItems));
                    }
                });
            }
        });
    }

    private void OpenAddKeyModal(AppRecord? defaultApp)
    {
        if (AvailableApps.Count == 0)
        {
            _navigateToAppDetail(null);
            return;
        }

        string initialBrand = defaultApp != null ? ResolveBrand(defaultApp) : AvailableBrands.FirstOrDefault() ?? "غير مصنف";
        SelectedBrandForKey = initialBrand;
        UpdateAvailableProgramsForKey();

        SelectedAppForKey = defaultApp ?? AvailableProgramsForKey.FirstOrDefault() ?? AvailableApps.FirstOrDefault();
        NewKeyType = "Serial";
        NewKeyLicenseType = "Retail";
        NewKeySerial = string.Empty;
        NewKeyActivationCode = string.Empty;
        NewKeyEmailOption = "غير مطلوب";
        NewKeyEmail = string.Empty;
        NewKeyStatus = LicenseStatus.Available;
        NewKeyVersion = string.Empty;
        NewKeyNotes = string.Empty;
        ShowAddKeyModal = true;
    }

    private void OpenAddProgramModalAction()
    {
        NewProgramName = string.Empty;
        NewProgramBrand = !string.Equals(SelectedBrand, AllBrandsLabel, StringComparison.Ordinal) ? SelectedBrand : Services.LocalizationService.T("Uncategorized", "غير مصنف");
        NewProgramCategory = "برنامج مكتبي";
        NewProgramDescription = string.Empty;
        ShowAddProgramModal = true;
    }

    private void OpenAddBrandModalAction()
    {
        NewBrandName = string.Empty;
        NewBrandNotes = string.Empty;
        ShowAddBrandModal = true;
    }

    private void OpenChangeBrandModal(ProgramLicenseGroupViewModel program)
    {
        TargetProgramForBrandChange = program;
        SelectedNewBrand = AvailableBrands.Contains(program.BrandName) ? program.BrandName : "غير مصنف";
        CustomNewBrandName = string.Empty;
        ShowChangeBrandModal = true;
    }

    private async Task ConfirmChangeBrandAsync(CancellationToken ct)
    {
        if (TargetProgramForBrandChange == null) return;

        string targetBrand = !string.IsNullOrWhiteSpace(CustomNewBrandName)
            ? CustomNewBrandName.Trim()
            : SelectedNewBrand?.Trim() ?? "غير مصنف";

        if (string.IsNullOrWhiteSpace(targetBrand)) targetBrand = "غير مصنف";

        var app = TargetProgramForBrandChange.App;
        var updatedApp = app with { Vendor = targetBrand == "غير مصنف" ? string.Empty : targetBrand };

        if (_vaultService != null)
        {
            await _vaultService.SaveAppRecordAsync(updatedApp, ct);
        }

        // Update in-memory
        TargetProgramForBrandChange.UpdateAppRecord(updatedApp, targetBrand);

        ShowChangeBrandModal = false;

        // Rebuild filter options and re-apply filter immediately
        RebuildBrandAndProgramFilterOptions();
        TriggerBackgroundFilter();
    }

    private async Task ConfirmAddKeyAsync(CancellationToken ct)
    {
        if (_vaultService == null || SelectedAppForKey == null) return;
        if (string.IsNullOrWhiteSpace(NewKeySerial) && string.IsNullOrWhiteSpace(NewKeyActivationCode))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var req = NewKeyEmailOption switch
        {
            "أي بريد" => EmailRequirement.AnyEmail,
            "بريد محدد" => EmailRequirement.Specific,
            _ => EmailRequirement.NotRequired
        };

        var lic = new LicenseEntry(
            Guid.NewGuid().ToString("N"),
            SelectedAppForKey.Id,
            NewKeySerial.Trim(),
            NewKeyActivationCode.Trim(),
            string.IsNullOrWhiteSpace(NewKeyLicenseType) ? "Retail" : NewKeyLicenseType.Trim(),
            NewKeyStatus,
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
            NewKeyNotes.Trim(),
            now,
            now,
            req == EmailRequirement.Specific ? NewKeyEmail.Trim() : string.Empty,
            req,
            NewKeyVersion.Trim(),
            string.Empty,
            string.IsNullOrWhiteSpace(NewKeyType) ? "Serial" : NewKeyType.Trim());

        await _vaultService.SaveLicenseEntryAsync(lic, ct);
        ShowAddKeyModal = false;

        // Add to in-memory group
        var targetProg = _allProgramGroups.FirstOrDefault(p => p.Id == SelectedAppForKey.Id);
        if (targetProg != null)
        {
            targetProg.AddRawLicense(lic);
        }

        TriggerBackgroundFilter();
    }

    private async Task ConfirmAddProgramAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NewProgramName)) return;

        string brand = !string.IsNullOrWhiteSpace(NewProgramBrand) ? NewProgramBrand.Trim() : "غير مصنف";
        string vendorDb = brand == "غير مصنف" ? string.Empty : brand;

        string? iconKey = null;
        if (!string.IsNullOrWhiteSpace(NewProgramIconPath) && File.Exists(NewProgramIconPath))
        {
            iconKey = await LocalIconService.Default.SaveCustomIconFromFileAsync(NewProgramIconPath, ct);
        }

        var now = DateTimeOffset.UtcNow;
        var app = new AppRecord(
            Guid.NewGuid().ToString("N"),
            NewProgramName.Trim(),
            vendorDb,
            string.Empty,
            NewProgramCategory.Trim(),
            string.Empty,
            string.Empty,
            string.Empty,
            NewProgramDescription.Trim(),
            Array.Empty<string>(),
            false,
            now,
            now,
            null,
            iconKey);

        if (_vaultService != null)
        {
            await _vaultService.SaveAppRecordAsync(app, ct);
        }

        _allApps.Add(app);
        AvailableApps.Add(app);

        var progVm = new ProgramLicenseGroupViewModel(
            app,
            brand,
            app.Category,
            null,
            onEdit: id => _navigateToAppDetail(id),
            onDelete: async id => await DeleteProgramAsync(id),
            onAddKey: id => OpenAddKeyModal(app),
            onChangeBrand: vm => OpenChangeBrandModal(vm),
            clipboard: _clipboard,
            onEditKey: k => _navigateToAppDetail(app.Id),
            onDeleteKey: async k => await DeleteKeyAsync(k.Id),
            onSaveApp: async updated => { if (_vaultService != null) await _vaultService.SaveAppRecordAsync(updated); });

        _allProgramGroups.Add(progVm);

        NewProgramName = string.Empty;
        NewProgramBrand = string.Empty;
        NewProgramDescription = string.Empty;
        NewProgramIconPath = null;
        ShowAddProgramModal = false;

        RebuildBrandAndProgramFilterOptions();
        TriggerBackgroundFilter();
    }

    private async Task ConfirmAddBrandAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NewBrandName)) return;

        string bName = NewBrandName.Trim();
        if (!AvailableBrands.Contains(bName))
        {
            AvailableBrands.Add(bName);
        }
        if (!Brands.Contains(bName))
        {
            Brands.Add(bName);
        }

        if (!string.IsNullOrWhiteSpace(NewBrandIconPath) && File.Exists(NewBrandIconPath))
        {
            await LocalIconService.Default.SetBrandCustomIconFromFileAsync(bName, NewBrandIconPath, ct);
            var match = BrandGroups.FirstOrDefault(b => string.Equals(b.BrandName, bName, StringComparison.OrdinalIgnoreCase));
            match?.RefreshIcon();
        }

        NewBrandName = string.Empty;
        NewBrandNotes = string.Empty;
        NewBrandIconPath = null;
        ShowAddBrandModal = false;
    }

    private async Task DeleteKeyAsync(string licenseId)
    {
        if (_vaultService == null) return;
        await _vaultService.DeleteLicenseEntryAsync(licenseId);

        foreach (var prog in _allProgramGroups)
        {
            prog.RemoveRawLicense(licenseId);
        }
    }

    private async Task DeleteProgramAsync(string appId)
    {
        if (_vaultService == null) return;
        await _vaultService.SoftDeleteAsync(appId);

        _allApps.RemoveAll(a => a.Id == appId);
        _allProgramGroups.RemoveAll(p => p.Id == appId);

        RebuildBrandAndProgramFilterOptions();
        TriggerBackgroundFilter();
    }

    public override void ClearSensitiveData()
    {
        NewKeySerial = string.Empty;
        NewKeyActivationCode = string.Empty;
        foreach (var p in _allProgramGroups)
        {
            foreach (var k in p.Keys) k.ClearSensitiveData();
        }
    }
}
