using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class DuplicateCandidateViewModel : ViewModelBase
{
    public string Id { get; }
    public string ItemType { get; }
    public string Title { get; }
    public string Details { get; }
    public DateTimeOffset CreatedAt { get; }
    public bool IsKeptOriginal { get; }

    public string BadgeText => IsKeptOriginal ? "الأصل (نحفظ)" : "نسخة مكررة (للحذف)";
    public string CreatedAtFormatted => CreatedAt.ToLocalTime().ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);

    public DuplicateCandidateViewModel(DuplicateCandidate model)
    {
        Id = model.Id;
        ItemType = model.ItemType;
        Title = model.Title;
        Details = model.Details;
        CreatedAt = model.CreatedAt;
        IsKeptOriginal = model.IsKeptOriginal;
    }
}

public class DuplicateGroupViewModel : ViewModelBase
{
    private readonly DuplicateGroup _model;

    public DuplicateCategory Category => _model.Category;
    public string Key => _model.Key;
    public string Title => _model.Title;
    public string Subtitle => _model.Subtitle;
    public int DuplicateCount => _model.DuplicateCount;
    public IEnumerable<string> DuplicateIds => _model.DuplicateIds;

    public ObservableCollection<DuplicateCandidateViewModel> Items { get; } = new();

    public DuplicateGroupViewModel(DuplicateGroup model)
    {
        _model = model;
        foreach (var item in model.Items)
        {
            Items.Add(new DuplicateCandidateViewModel(item));
        }
    }
}

public class VaultCleanupViewModel : ViewModelBase
{
    private readonly VaultService _vaultService;
    private readonly Action _navigateBack;
    private readonly List<DuplicateGroupViewModel> _allGroups = new();

    private bool _isScanning;
    public bool IsScanning
    {
        get => _isScanning;
        set => SetProperty(ref _isScanning, value);
    }

    private bool _isCleaning;
    public bool IsCleaning
    {
        get => _isCleaning;
        set => SetProperty(ref _isCleaning, value);
    }

    private string _statusMessage = string.Empty;
    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    private int _totalDuplicates;
    public int TotalDuplicates
    {
        get => _totalDuplicates;
        set { SetProperty(ref _totalDuplicates, value); OnPropertyChanged(nameof(HasDuplicates)); }
    }

    public bool HasDuplicates => TotalDuplicates > 0;

    private int _licenseDuplicates;
    public int LicenseDuplicates
    {
        get => _licenseDuplicates;
        set => SetProperty(ref _licenseDuplicates, value);
    }

    private int _loginDuplicates;
    public int LoginDuplicates
    {
        get => _loginDuplicates;
        set => SetProperty(ref _loginDuplicates, value);
    }

    private int _websiteDuplicates;
    public int WebsiteDuplicates
    {
        get => _websiteDuplicates;
        set => SetProperty(ref _websiteDuplicates, value);
    }

    private int _appDuplicates;
    public int AppDuplicates
    {
        get => _appDuplicates;
        set => SetProperty(ref _appDuplicates, value);
    }

    private string _selectedFilter = "الكل";
    public string SelectedFilter
    {
        get => _selectedFilter;
        set
        {
            if (SetProperty(ref _selectedFilter, value))
            {
                ApplyFilter();
            }
        }
    }

    public ObservableRangeCollection<DuplicateGroupViewModel> Groups { get; } = new();

    public ICommand ScanCommand { get; }
    public ICommand MoveAllToTrashCommand { get; }
    public ICommand PurgeAllCommand => MoveAllToTrashCommand;
    public ICommand HardDeleteAllCommand { get; }
    public ICommand MoveGroupToTrashCommand { get; }
    public ICommand PurgeGroupCommand => MoveGroupToTrashCommand;
    public ICommand HardDeleteGroupCommand { get; }
    public ICommand SelectFilterCommand { get; }
    public ICommand NavigateBackCommand { get; }

    // Parameterless constructor for design / XAML preview
    public VaultCleanupViewModel()
    {
        _vaultService = null!;
        _navigateBack = () => { };
        ScanCommand = new RelayCommand(() => { });
        MoveAllToTrashCommand = new RelayCommand(() => { });
        HardDeleteAllCommand = new RelayCommand(() => { });
        MoveGroupToTrashCommand = new RelayCommand<DuplicateGroupViewModel>(_ => { });
        HardDeleteGroupCommand = new RelayCommand<DuplicateGroupViewModel>(_ => { });
        SelectFilterCommand = new RelayCommand<string>(f => SelectedFilter = f ?? "الكل");
        NavigateBackCommand = new RelayCommand(() => { });
    }

    public VaultCleanupViewModel(VaultService vaultService, Action navigateBack)
    {
        _vaultService = vaultService ?? throw new ArgumentNullException(nameof(vaultService));
        _navigateBack = navigateBack ?? throw new ArgumentNullException(nameof(navigateBack));

        ScanCommand = new AsyncRelayCommand(ScanVaultAsync);
        MoveAllToTrashCommand = new AsyncRelayCommand(MoveAllDuplicatesToTrashAsync);
        HardDeleteAllCommand = new AsyncRelayCommand(HardDeleteAllDuplicatesAsync);
        MoveGroupToTrashCommand = new AsyncRelayCommand<DuplicateGroupViewModel>(MoveGroupToTrashAsync);
        HardDeleteGroupCommand = new AsyncRelayCommand<DuplicateGroupViewModel>(HardDeleteGroupAsync);
        SelectFilterCommand = new RelayCommand<string>(f => SelectedFilter = f ?? "الكل");
        NavigateBackCommand = new RelayCommand(_navigateBack);
    }

    public async Task ScanVaultAsync()
    {
        if (IsScanning || IsCleaning) return;
        IsScanning = true;
        StatusMessage = "جارٍ فحص سجلات الخزنة والبحث عن التكرارات...";

        try
        {
            var licensesTask = _vaultService.ListAllLicensesAsync();
            var loginsTask = _vaultService.ListAllWebsiteLoginsAsync();
            var websitesTask = _vaultService.ListWebsitesAsync(false);
            var appsTask = _vaultService.ListAppRecordsAsync(false);

            await Task.WhenAll(licensesTask, loginsTask, websitesTask, appsTask);

            var websites = await websitesTask;
            var apps = await appsTask;
            var licenses = await licensesTask;
            var logins = await loginsTask;

            var (report, groupVms) = await Task.Run(() =>
            {
                var appNames = apps.ToDictionary(a => a.Id, a => a.Name);
                var webNames = websites.ToDictionary(w => w.Id, w => w.Name);
                var r = VaultDeduplicationAnalyzer.Analyze(licenses, logins, websites, apps, appNames, webNames);
                var vms = r.Groups.Select(g => new DuplicateGroupViewModel(g)).ToList();
                return (r, vms);
            });

            _allGroups.Clear();
            _allGroups.AddRange(groupVms);

            TotalDuplicates = report.TotalDuplicates;
            LicenseDuplicates = report.LicenseDuplicates;
            LoginDuplicates = report.LoginDuplicates;
            WebsiteDuplicates = report.WebsiteDuplicates;
            AppDuplicates = report.AppDuplicates;

            ApplyFilter();

            StatusMessage = report.TotalDuplicates > 0
                ? $"تم اكتشاف {report.TotalDuplicates} عنصر مكرر في {report.Groups.Count} مجموعة."
                : "الخزنة نظيفة تماماً ولا تحتوي على تكرارات.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"حدث خطأ أثناء الفحص: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
        }
    }

    public async Task MoveAllDuplicatesToTrashAsync()
    {
        if (IsScanning || IsCleaning || TotalDuplicates == 0) return;
        IsCleaning = true;
        StatusMessage = "جارٍ نقل كافة النسخ المكررة إلى سلة المحذوفات...";

        try
        {
            var duplicateIds = _allGroups.SelectMany(g => g.DuplicateIds).Distinct().ToList();
            if (duplicateIds.Count > 0)
            {
                await _vaultService.SoftDeleteBatchAsync(duplicateIds);
                StatusMessage = $"تم نقل {duplicateIds.Count} عنصر مكرر بنجاح إلى سلة المحذوفات! يمكنك مراجعتها هناك أو استعادتها.";
            }

            await ScanVaultAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"حدث خطأ أثناء النقل إلى السلة: {ex.Message}";
        }
        finally
        {
            IsCleaning = false;
        }
    }

    public async Task HardDeleteAllDuplicatesAsync()
    {
        if (IsScanning || IsCleaning || TotalDuplicates == 0) return;

        var confirm = MessageBox.Show(
            $"تحذير أمني: سيتم حذف جميع النسخ المكررة ({TotalDuplicates} عنصر) نهائياً وفورياً من الخزنة المشفرة دون المرور بسلة المحذوفات.\n\nهل أنت متأكد من الحذف النهائي الدائم؟",
            "تأكيد الحذف النهائي الدائم",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        IsCleaning = true;
        StatusMessage = "جارٍ الحذف النهائي الدائم للنسخ المكررة...";

        try
        {
            var duplicateIds = _allGroups.SelectMany(g => g.DuplicateIds).Distinct().ToList();
            if (duplicateIds.Count > 0)
            {
                await _vaultService.HardDeleteBatchAsync(duplicateIds);
                StatusMessage = $"تم حذف {duplicateIds.Count} عنصر مكرر نهائياً بنجاح!";
            }

            await ScanVaultAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"حدث خطأ أثناء الحذف النهائي: {ex.Message}";
        }
        finally
        {
            IsCleaning = false;
        }
    }

    public async Task MoveGroupToTrashAsync(DuplicateGroupViewModel? group)
    {
        if (group == null || IsCleaning || IsScanning) return;
        IsCleaning = true;
        try
        {
            var duplicateIds = group.DuplicateIds.ToList();
            if (duplicateIds.Count > 0)
            {
                await _vaultService.SoftDeleteBatchAsync(duplicateIds);
                StatusMessage = $"تم نقل {duplicateIds.Count} عنصر مكرر إلى سلة المحذوفات.";
            }
            await ScanVaultAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"حدث خطأ أثناء نقل المجموعة للسلة: {ex.Message}";
        }
        finally
        {
            IsCleaning = false;
        }
    }

    public async Task HardDeleteGroupAsync(DuplicateGroupViewModel? group)
    {
        if (group == null || IsCleaning || IsScanning) return;

        var confirm = MessageBox.Show(
            $"هل تريد حذف مكررات هذه المجموعة ({group.DuplicateCount} مكرر) نهائياً دون نقلها للسلة؟",
            "حذف نهائي للمجموعة",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        IsCleaning = true;
        try
        {
            var duplicateIds = group.DuplicateIds.ToList();
            if (duplicateIds.Count > 0)
            {
                await _vaultService.HardDeleteBatchAsync(duplicateIds);
                StatusMessage = $"تم حذف مكررات المجموعة نهائياً.";
            }
            await ScanVaultAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"حدث خطأ أثناء الحذف النهائي: {ex.Message}";
        }
        finally
        {
            IsCleaning = false;
        }
    }

    private void ApplyFilter()
    {
        var filtered = _selectedFilter switch
        {
            "التراخيص" => _allGroups.Where(g => g.Category == DuplicateCategory.License),
            "بيانات الدخول" => _allGroups.Where(g => g.Category == DuplicateCategory.WebsiteLogin),
            "المواقع" => _allGroups.Where(g => g.Category == DuplicateCategory.Website),
            "التطبيقات" => _allGroups.Where(g => g.Category == DuplicateCategory.Application),
            _ => _allGroups
        };

        Groups.ReplaceRange(filtered);
    }
}
