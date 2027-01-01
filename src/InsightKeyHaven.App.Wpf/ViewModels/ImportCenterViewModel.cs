using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.ImportExport;
using Microsoft.Win32;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class ImportCenterViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;
    public ObservableCollection<string> ImportWarnings { get; } = new();
    public bool IsLoading { get; private set; }

    private readonly Action<string>? _onNavigate;
    private readonly List<IImportAdapter> _adapters;
    private readonly List<ImportItemViewModel> _allItems = new();

    private string _selectedPath = string.Empty;
    public string SelectedPath
    {
        get => _selectedPath;
        private set => SetProperty(ref _selectedPath, value);
    }

    private bool _isFolderMode;
    public bool IsFolderMode
    {
        get => _isFolderMode;
        private set => SetProperty(ref _isFolderMode, value);
    }

    private bool _hasLoadedItems;
    public bool HasLoadedItems
    {
        get => _hasLoadedItems;
        private set
        {
            if (SetProperty(ref _hasLoadedItems, value))
            {
                (ExecuteImportCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
                NotifyStickyBarProperties();
            }
        }
    }

    private bool _isImporting;
    public bool IsImporting
    {
        get => _isImporting;
        private set
        {
            if (SetProperty(ref _isImporting, value))
                NotifyStickyBarProperties();
        }
    }

    private bool _isImportCompleted;
    public bool IsImportCompleted
    {
        get => _isImportCompleted;
        private set
        {
            if (SetProperty(ref _isImportCompleted, value))
                NotifyStickyBarProperties();
        }
    }

    private double _importProgress;
    public double ImportProgress
    {
        get => _importProgress;
        set => SetProperty(ref _importProgress, value);
    }

    public string StickySaveButtonText => IsImporting
        ? Services.LocalizationService.T("Encrypting & saving to vault...", "جارٍ التشفير والحفظ في الخزنة...")
        : (ValidItemsCount > 0
            ? Services.LocalizationService.T($"💾 Save & Import ({ValidItemsCount:N0}) Items", $"💾 حفظ واستيراد ({ValidItemsCount:N0}) عنصراً إلى الخزنة")
            : Services.LocalizationService.T("Save & Import to Vault", "حفظ واستيراد إلى الخزنة"));

    public string StickySummaryText => HasLoadedItems
        ? Services.LocalizationService.T(
            $"Detected {TotalItemsCount:N0} records ({ValidItemsCount:N0} ready, {DuplicatesCount:N0} duplicates skipped)",
            $"تم كشف {TotalItemsCount:N0} سجلاً ({ValidItemsCount:N0} جاهزة للحفظ، {DuplicatesCount:N0} مكررات مستبعدة)")
        : Services.LocalizationService.T("No records ready", "لا توجد سجلات جاهزة");

    public string StickySubtitleText => IsImportCompleted
        ? Services.LocalizationService.T(
            $"✅ Successfully encrypted and saved {ImportedCount:N0} records locally",
            $"✅ تم حفظ وتشفير {ImportedCount:N0} سجلاً بنجاح في قاعدة البيانات المحلية المشفرة")
        : Services.LocalizationService.T(
            "Click the button to encrypt and store records in your local vault",
            "اضغط على الزر لحفظ وتشفير السجلات داخل قاعدة البيانات المحلية المشفرة");

    public bool CanExecuteImport => HasLoadedItems && !IsImporting && !IsLoading && ValidItemsCount > 0 && !IsImportCompleted;

    public void NotifyStickyBarProperties()
    {
        OnPropertyChanged(nameof(StickySaveButtonText));
        OnPropertyChanged(nameof(StickySummaryText));
        OnPropertyChanged(nameof(StickySubtitleText));
        OnPropertyChanged(nameof(CanExecuteImport));
        (ExecuteImportCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
    }

    private string _statusMessage = string.Empty;
    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    private string _detectedFormatName = string.Empty;
    public string DetectedFormatName
    {
        get => _detectedFormatName;
        private set => SetProperty(ref _detectedFormatName, value);
    }

    private string _detectionSummary = string.Empty;
    public string DetectionSummary
    {
        get => _detectionSummary;
        private set => SetProperty(ref _detectionSummary, value);
    }

    private string _confidenceBadge = string.Empty;
    public string ConfidenceBadge
    {
        get => _confidenceBadge;
        private set => SetProperty(ref _confidenceBadge, value);
    }

    private bool _showSecrets;
    public bool ShowSecrets
    {
        get => _showSecrets;
        set
        {
            if (SetProperty(ref _showSecrets, value))
            {
                OnPropertyChanged(nameof(SecretsButtonText));
                foreach (var item in _allItems)
                {
                    item.SetGlobalReveal(value);
                }
            }
        }
    }

    public string SecretsButtonText => ShowSecrets
        ? Services.LocalizationService.T("Hide Secrets", "حجب الأسرار")
        : Services.LocalizationService.T("Reveal Secrets", "إظهار الأسرار");

    private bool _sourceCleanupRecommended;
    public bool SourceCleanupRecommended
    {
        get => _sourceCleanupRecommended;
        private set => SetProperty(ref _sourceCleanupRecommended, value);
    }

    private int _totalFilesCount;
    public int TotalFilesCount
    {
        get => _totalFilesCount;
        private set => SetProperty(ref _totalFilesCount, value);
    }

    private int _totalItemsCount;
    public int TotalItemsCount
    {
        get => _totalItemsCount;
        private set => SetProperty(ref _totalItemsCount, value);
    }

    private int _validItemsCount;
    public int ValidItemsCount
    {
        get => _validItemsCount;
        private set => SetProperty(ref _validItemsCount, value);
    }

    private int _duplicatesCount;
    public int DuplicatesCount
    {
        get => _duplicatesCount;
        private set => SetProperty(ref _duplicatesCount, value);
    }

    private int _needsReviewCount;
    public int NeedsReviewCount
    {
        get => _needsReviewCount;
        private set => SetProperty(ref _needsReviewCount, value);
    }

    private int _importedCount;
    public int ImportedCount
    {
        get => _importedCount;
        private set => SetProperty(ref _importedCount, value);
    }

    private string _activeFilter = "All";
    public string ActiveFilter
    {
        get => _activeFilter;
        set
        {
            if (SetProperty(ref _activeFilter, value))
            {
                ApplyFilter();
            }
        }
    }

    public ObservableCollection<ImportItemViewModel> DisplayedItems { get; } = new();
    public ObservableCollection<RejectedRecord> RejectedRecords { get; } = new();

    private int _rejectedItemsCount;
    public int RejectedItemsCount
    {
        get => _rejectedItemsCount;
        private set
        {
            if (SetProperty(ref _rejectedItemsCount, value))
            {
                OnPropertyChanged(nameof(HasRejectedRecords));
            }
        }
    }

    public bool HasRejectedRecords => RejectedItemsCount > 0;

    private int _conflictingDuplicatesCount;
    public int ConflictingDuplicatesCount
    {
        get => _conflictingDuplicatesCount;
        private set => SetProperty(ref _conflictingDuplicatesCount, value);
    }

    private bool _showRejectedRecords;
    public bool ShowRejectedRecords
    {
        get => _showRejectedRecords;
        set => SetProperty(ref _showRejectedRecords, value);
    }

    private ExportFormat _selectedExportFormat = ExportFormat.Xlsx;
    public ExportFormat SelectedExportFormat
    {
        get => _selectedExportFormat;
        set
        {
            if (SetProperty(ref _selectedExportFormat, value))
            {
                OnPropertyChanged(nameof(IsFormatXlsx));
                OnPropertyChanged(nameof(IsFormatCsv));
                OnPropertyChanged(nameof(IsFormatJson));
                OnPropertyChanged(nameof(IsFormatXml));
                OnPropertyChanged(nameof(IsFormatHtml));
                OnPropertyChanged(nameof(IsFormatTxt));
            }
        }
    }

    public bool IsFormatXlsx
    {
        get => SelectedExportFormat == ExportFormat.Xlsx;
        set { if (value) SelectedExportFormat = ExportFormat.Xlsx; }
    }

    public bool IsFormatCsv
    {
        get => SelectedExportFormat == ExportFormat.CanonicalCsv;
        set { if (value) SelectedExportFormat = ExportFormat.CanonicalCsv; }
    }

    public bool IsFormatJson
    {
        get => SelectedExportFormat == ExportFormat.Json;
        set { if (value) SelectedExportFormat = ExportFormat.Json; }
    }

    public bool IsFormatXml
    {
        get => SelectedExportFormat == ExportFormat.Xml;
        set { if (value) SelectedExportFormat = ExportFormat.Xml; }
    }

    public bool IsFormatHtml
    {
        get => SelectedExportFormat == ExportFormat.Html;
        set { if (value) SelectedExportFormat = ExportFormat.Html; }
    }

    public bool IsFormatTxt
    {
        get => SelectedExportFormat == ExportFormat.Txt;
        set { if (value) SelectedExportFormat = ExportFormat.Txt; }
    }

    private bool _exportIncludeSensitive;
    public bool ExportIncludeSensitive
    {
        get => _exportIncludeSensitive;
        set => SetProperty(ref _exportIncludeSensitive, value);
    }

    private string _exportScope = "All";
    public string ExportScope
    {
        get => _exportScope;
        set => SetProperty(ref _exportScope, value);
    }

    private bool _isExporting;
    public bool IsExporting
    {
        get => _isExporting;
        private set => SetProperty(ref _isExporting, value);
    }

    private string _exportStatusMessage = string.Empty;
    public string ExportStatusMessage
    {
        get => _exportStatusMessage;
        private set => SetProperty(ref _exportStatusMessage, value);
    }

    public ICommand SelectFileCommand { get; }
    public ICommand SelectFolderCommand { get; }
    public ICommand DownloadTemplateCommand { get; }
    public ICommand ToggleSecretsCommand { get; }
    public ICommand SelectAllCommand { get; }
    public ICommand DeselectAllCommand { get; }
    public ICommand ExecuteImportCommand { get; }
    public ICommand DismissCleanupCommand { get; }
    public ICommand SetFilterCommand { get; }
    public ICommand ToggleRejectedRecordsCommand { get; }
    public ICommand ExportCommand { get; }
    public ICommand ExportCleanupWorkbookCommand { get; }

    // Designer / QA Constructor
    public ImportCenterViewModel()
    {
        _adapters = new List<IImportAdapter>
        {
            new CanonicalCsvAdapter(),
            new BitwardenJsonAdapter(),
            new BitwardenCsvAdapter(),
            new OnePasswordCsvAdapter(),
            new KeePassCsvAdapter(),
            new EdgeCsvAdapter(),
            new ChromeCsvAdapter(),
            new StructuredWebsiteTxtAdapter(),
            new SoftwareKeyListIniAdapter(),
            new EmailRegistrationPairAdapter(),
            new SimpleAppKeyAdapter(),
            new MultiCodeAppAdapter(),
            new ManualMappingAdapter()
        };

        _selectedPath = Services.LocalizationService.T("v0.5 Import Package (49 files)", "حزمة ملفات استيراد v0.5 (49 ملفاً)");
        _isFolderMode = true;
        _hasLoadedItems = true;
        _totalFilesCount = 49;
        _totalItemsCount = 284;
        _validItemsCount = 276;
        _duplicatesCount = 6;
        _needsReviewCount = 2;
        _detectedFormatName = Services.LocalizationService.T("Smart Auto-Format Detector", "كاشف التنسيقات الذكي التلقائي");
        _detectionSummary = Services.LocalizationService.T(
            "Detected Edge passwords, email/license pairs, and software key lists",
            "تم التعرف على كلمات مرور Edge، أزواج بريد وتراخيص، وقوائم مفاتيح البرامج");
        _confidenceBadge = Services.LocalizationService.T("High", "عالية (High)");

        var sampleItem1 = new ImportItem
        {
            ItemType = ImportItemType.WebsiteLogin,
            DisplayTitle = "حساب مايكروسوفت",
            ParentName = "account.live.com",
            UsernameOrEmail = "hamoud.alarifi@hotmail.com",
            PrimarySecret = "771712",
            Subtitle = "hamoud.alarifi@hotmail.com",
            SourceFile = "Microsoft Edge Passwords.csv",
            IsValid = true
        };
        var sampleItem2 = new ImportItem
        {
            ItemType = ImportItemType.LicenseEntry,
            DisplayTitle = "ترخيص SoftOrbits Photo Makeup",
            ParentName = "SoftOrbits Photo Makeup",
            PrimarySecret = "DEMO-ONLY-KEY1",
            Subtitle = "DEMO-ONLY-KEY1",
            SourceFile = "SoftOrbits Digital Photo Suite.ini",
            IsValid = true
        };
        var sampleItem3 = new ImportItem
        {
            ItemType = ImportItemType.LicenseEntry,
            DisplayTitle = "ترخيص FliFlik Voice Changer",
            ParentName = "FliFlik Voice Changer",
            UsernameOrEmail = "demo@example.test",
            PrimarySecret = "DEMO-ONLY-KEY1",
            Subtitle = "demo@example.test",
            SourceFile = "FliFlik Voice Changer KEYS.INI",
            NeedsReview = true,
            ReviewReason = "تم رصد تكرار بريد إلكتروني قبل رمز التسجيل",
            IsValid = true
        };

        _allItems.Add(new ImportItemViewModel(sampleItem1));
        _allItems.Add(new ImportItemViewModel(sampleItem2));
        _allItems.Add(new ImportItemViewModel(sampleItem3));

        RejectedRecords.Add(new RejectedRecord(
            14,
            "passwords_backup.csv",
            CanonicalRecordType.WebsiteLogin,
            "حساب بريد إلكتروني (بدون كلمة مرور)",
            "demo@example.test",
            "هوية الدخول موجودة ولكن حقل كلمة المرور فارغ تماماً",
            "استبعد حسب القواعد الصارمة (Strict Missing-Credential Rule)"
        ));
        RejectedItemsCount = RejectedRecords.Count;

        ApplyFilter();

        SelectFileCommand = new RelayCommand(() => { });
        SelectFolderCommand = new RelayCommand(() => { });
        DownloadTemplateCommand = new RelayCommand(() => { });
        ToggleSecretsCommand = new RelayCommand(() => ShowSecrets = !ShowSecrets);
        SelectAllCommand = new RelayCommand(() => { });
        DeselectAllCommand = new RelayCommand(() => { });
        ExecuteImportCommand = new RelayCommand(() => { });
        DismissCleanupCommand = new RelayCommand(() => SourceCleanupRecommended = false);
        SetFilterCommand = new RelayCommand<string>(f => ActiveFilter = f ?? "All");
        ToggleRejectedRecordsCommand = new RelayCommand(() => ShowRejectedRecords = !ShowRejectedRecords);
        ExportCommand = new RelayCommand(() => { });
        ExportCleanupWorkbookCommand = new RelayCommand(() => { });
    }

    public ImportCenterViewModel(VaultService vaultService, Action<string>? onNavigate = null)
    {
        _vaultService = vaultService ?? throw new ArgumentNullException(nameof(vaultService));
        _onNavigate = onNavigate;

        _adapters = new List<IImportAdapter>
        {
            new CanonicalCsvAdapter(),
            new BitwardenJsonAdapter(),
            new BitwardenCsvAdapter(),
            new OnePasswordCsvAdapter(),
            new KeePassCsvAdapter(),
            new EdgeCsvAdapter(),
            new ChromeCsvAdapter(),
            new StructuredWebsiteTxtAdapter(),
            new SoftwareKeyListIniAdapter(),
            new EmailRegistrationPairAdapter(),
            new SimpleAppKeyAdapter(),
            new MultiCodeAppAdapter(),
            new ManualMappingAdapter()
        };

        SelectFileCommand = new AsyncRelayCommand(SelectFileAsync);
        SelectFolderCommand = new AsyncRelayCommand(SelectFolderAsync);
        DownloadTemplateCommand = new RelayCommand(DownloadTemplate);
        ToggleSecretsCommand = new RelayCommand(() => ShowSecrets = !ShowSecrets);
        SelectAllCommand = new RelayCommand(SelectAll);
        DeselectAllCommand = new RelayCommand(DeselectAll);
        ExecuteImportCommand = new AsyncRelayCommand(ExecuteImportAsync, () => HasLoadedItems && !IsImporting);
        DismissCleanupCommand = new RelayCommand(() => SourceCleanupRecommended = false);
        SetFilterCommand = new RelayCommand<string>(f => ActiveFilter = f ?? "All");
        ToggleRejectedRecordsCommand = new RelayCommand(() => ShowRejectedRecords = !ShowRejectedRecords);
        ExportCommand = new AsyncRelayCommand(ExportAsync, () => !IsExporting);
        ExportCleanupWorkbookCommand = new AsyncRelayCommand(ExportCleanupWorkbookAsync, () => !IsExporting);
    }

    private async Task SelectFileAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "اختيار ملف لاستيراده إلى الخزنة",
            Filter = "جميع الملفات المدعومة (*.csv;*.tsv;*.xlsx;*.ini;*.txt;*.cfg;*.json;*.zip)|*.csv;*.tsv;*.xlsx;*.ini;*.txt;*.cfg;*.json;*.zip|أرشيف ZIP (*.zip)|*.zip|ملفات JSON (*.json)|*.json|ملفات CSV (*.csv)|*.csv|ملفات INI (*.ini;*.cfg)|*.ini;*.cfg|ملفات نصية (*.txt)|*.txt|كل الملفات (*.*)|*.*",
            Multiselect = true
        };

        if (dialog.ShowDialog() == true)
        {
            await LoadPathsAsync(dialog.FileNames);
        }
    }

    private async Task SelectFolderAsync()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "اختيار مجلد يحتوي على ملفات للاستيراد الجماعي",
            Multiselect = false
        };

        if (dialog.ShowDialog() == true)
        {
            await LoadFolderAsync(dialog.FolderName);
        }
    }

    public Task LoadSingleFileAsync(string filePath) => LoadPathsAsync([filePath]);
    public Task LoadFolderAsync(string folderPath) => LoadPathsAsync([folderPath]);

    public async Task LoadPathsAsync(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (IsLoading || IsImporting) return;
        IsLoading = true;
        HasLoadedItems = false;
        ImportWarnings.Clear(); RejectedRecords.Clear();
        var items = new List<ImportItem>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        TotalFilesCount = 0;
        try
        {
            var selected = paths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            SelectedPath = string.Join("; ", selected);
            IsFolderMode = selected.Any(Directory.Exists);
            StatusMessage = "جارٍ قراءة الملفات وتصنيفها؛ لم يتم حفظ أي بيانات بعد...";
            async Task<AdapterParseResult> ParseOnce(string path, FileDetectionResult detection, CancellationToken ct)
            {
                if (!visited.Add(Path.GetFullPath(path))) return new AdapterParseResult();
                TotalFilesCount++;
                try { return await ParseFileForPreviewAsync(path, detection, ct); }
                catch (InvalidDataException ex) { return new AdapterParseResult { Warnings = { Path.GetFileName(path) + ": " + ex.Message } }; }
                catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
                {
                    return new AdapterParseResult { Warnings = { "تعذرت قراءة ملف: " + Path.GetFileName(path) + "؛ لم تُستورد بياناته، ويمكن متابعة بقية الملفات." } };
                }
            }
            foreach (string path in selected)
            {
                if (Directory.Exists(path))
                {
                    var scanner = new FolderScanner(_adapters) { ParseFileAsync = ParseOnce };
                    var (_, parsedItems) = await scanner.ScanAndParseFolderAsync(path);
                    items.AddRange(parsedItems);
                    foreach (var warning in scanner.Warnings) ImportWarnings.Add(warning);
                    if (scanner.SkippedFileCount > 0) ImportWarnings.Add($"تم تجاوز {scanner.SkippedFileCount:N0} ملفاً غير مدعوم أو ملف نظام داخل المجلد.");
                }
                else if (File.Exists(path) && FolderScanner.IsSupported(path))
                {
                    var detection = await ImportDetector.DetectAsync(path);
                    DetectedFormatName = detection.DetectedFormatName; DetectionSummary = detection.SummaryAr;
                    var parsed = await ParseOnce(path, detection, default);
                    items.AddRange(parsed.Items);
                    foreach (var warning in parsed.Warnings.Concat(parsed.Errors)) ImportWarnings.Add(warning);
                    foreach (var rejected in parsed.RejectedRecords) RejectedRecords.Add(rejected);
                }
                else ImportWarnings.Add("تم تجاوز مسار غير موجود أو نوع ملف غير مدعوم.");
            }
            if (TotalFilesCount > 1)
            {
                DetectedFormatName = $"استيراد جماعي — {TotalFilesCount:N0} ملفاً";
                DetectionSummary = "تحليل المجلدات الفرعية والملفات وتجميع المنتجات والحسابات";
            }
            ConfidenceBadge = "راجع المعاينة قبل الحفظ";
            RejectedItemsCount = RejectedRecords.Count;
            await ProcessAndDisplayItemsAsync(items);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _allItems.Clear(); DisplayedItems.Clear(); HasLoadedItems = false;
            StatusMessage = "تعذر إكمال المعاينة. لم يتم حفظ بيانات؛ تحقق من الملف ومن فتح الخزنة.";
            ImportWarnings.Add("تعذرت القراءة أو مطابقة الخزنة؛ توقف الحفظ حتى تكتمل معاينة جديدة.");
        }
        finally { IsLoading = false; OnPropertyChanged(nameof(IsLoading)); NotifyStickyBarProperties(); }
    }

    private async Task<AdapterParseResult> ParseFileForPreviewAsync(string path, FileDetectionResult detection, CancellationToken ct)
    {
        if (new FileInfo(path).Length > 50 * 1024 * 1024) throw new InvalidDataException("حجم الملف يتجاوز حد الاستيراد.");
        if (Path.GetExtension(path).Equals(".zip", StringComparison.OrdinalIgnoreCase))
            return new AdapterParseResult { Items = await ArchiveImportProcessor.ProcessArchiveAsync(path, _adapters, ct) };
        if (detection.DetectedAdapterId == "manual_mapping" && Path.GetExtension(path).ToLowerInvariant() is ".csv" or ".tsv" or ".xlsx")
        {
            var result = new AdapterParseResult { SourceFile = path, AdapterId = "manual_mapping" };
            var tables = await Task.Run(() => TabularImportReader.ReadAsync(path, ct), ct);
            if (tables.Any(t => t.Sheet == "00_Export_Info") && tables.Any(t => t.Sheet == "02_Applications"))
            {
                var cleanup = await Task.Run(() => CleanupWorkbookImportAdapter.Parse(path), ct);
                if (tables.Any(t => t.Rows.Any(r => r.Any(c => c.StartsWith('=')))))
                    foreach (var item in cleanup.Items) { item.NeedsReview = true; item.IsSelectedForImport = false; item.ReviewReason = "المصنف يحتوي صيغاً؛ راجع القيم قبل الحفظ"; }
                return cleanup;
            }
            foreach (var table in tables)
            {
                if (table.Headers.Contains("Record_Type", StringComparer.OrdinalIgnoreCase))
                { result.Items.AddRange(TabularImportReader.Parse(table).Items); continue; }
                Dictionary<string, string> mapping = TabularImportReader.SuggestMappings(table.Headers);
                if (_vaultService != null)
                {
                    var profiles = await MappingProfileStore.LoadProfilesAsync(_vaultService.ConfigurationDirectory, ct);
                    var profile = MappingProfileStore.FindBestMatch(profiles, table.HeaderSignature);
                    if (profile != null) mapping = profile.FieldMappings;
                    // A saved mapping is reused; custom schemas are reviewed once before it is saved.
                    if (profile == null && System.Windows.Application.Current != null)
                    {
                        var dialog = new Views.ImportMappingDialog(table, mapping) { Owner = System.Windows.Application.Current.MainWindow };
                        if (dialog.ShowDialog() != true) { result.Warnings.Add($"تم إلغاء تعيين أعمدة الورقة {table.Sheet}؛ لم تُستورد صفوفها."); continue; }
                        mapping = dialog.FieldMappings;
                        if (dialog.SaveProfile)
                        {
                            string id = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(table.HeaderSignature)));
                            await MappingProfileStore.SaveProfileAsync(_vaultService.ConfigurationDirectory,
                                new MappingProfile(id, "تعيين أعمدة محفوظ", table.HeaderSignature, mapping, DateTimeOffset.UtcNow), ct);
                        }
                    }
                }
                var parsed = TabularImportReader.Parse(table, mapping);
                result.Items.AddRange(parsed.Items);
            }
            return result;
        }
        var adapter = _adapters.FirstOrDefault(a => a.CanHandle(detection)) ?? _adapters.OfType<ManualMappingAdapter>().First();
        var parseResult = await Task.Run(() => adapter.ParseAsync(path, detection, ct), ct);
        foreach (var item in parseResult.Items)
        {
            item.SourceFile = Path.GetFullPath(path);
            if (item.Subtitle == item.PrimarySecret) item.Subtitle = "قيمة سرية";
        }
        return parseResult;
    }

    public async Task ReviewItemAsync(ImportItemViewModel? item)
    {
        if (item == null || IsImporting || IsLoading || System.Windows.Application.Current == null) return;
        string? oldReason = item.ReviewReason;
        var dialog = new Views.ImportRecordDialog(item.Model) { Owner = System.Windows.Application.Current.MainWindow };
        if (dialog.ShowDialog() == true)
        {
            if (item.ItemType is ImportItemType.Application or ImportItemType.Website)
                foreach (var child in _allItems.Where(i => i.ParentTempId == item.TempId))
                {
                    child.Model.ParentName = item.DisplayTitle; child.Model.Vendor = item.Model.Vendor;
                    if (child.Model.ReviewReason == oldReason || child.Model.ReviewReason == "السجل الأب يحتاج مراجعة قبل الربط")
                    { child.Model.NeedsReview = false; child.Model.ReviewReason = null; child.Model.IsSelectedForImport = true; }
                }
            await ProcessAndDisplayItemsAsync(_allItems.Select(i => i.Model).ToList());
        }
    }

    private async Task ProcessAndDisplayItemsAsync(List<ImportItem> items)
    {
        await RefreshDuplicateStateAsync(items);

        _allItems.Clear();
        foreach (var item in items)
        {
            if (!item.ExtraFields.ContainsKey("__provenance_saved"))
            {
                string metadata = "Source: " + item.SourceFile + (item.SourceLine > 0 ? " | Row/Line: " + item.SourceLine : "");
                if (item.ExtraFields.Count > 0) metadata += " | Fields: " + System.Text.Json.JsonSerializer.Serialize(item.ExtraFields);
                item.Notes = string.IsNullOrWhiteSpace(item.Notes) ? metadata : item.Notes + Environment.NewLine + metadata;
                item.ExtraFields["__provenance_saved"] = "true";
            }
            var vm = new ImportItemViewModel(item);
            vm.SetGlobalReveal(ShowSecrets);
            _allItems.Add(vm);
        }

        TotalItemsCount = _allItems.Count;
        ValidItemsCount = _allItems.Count(i => i.IsValid && !i.IsDuplicate && !i.NeedsReview);
        DuplicatesCount = _allItems.Count(i => i.IsDuplicate);
        NeedsReviewCount = _allItems.Count(i => i.NeedsReview);

        ApplyFilter();

        HasLoadedItems = _allItems.Count > 0;
        IsImportCompleted = false;
        ImportProgress = 0;
        StatusMessage = $"تم تجهيز {ValidItemsCount} عنصراً جاهزاً للاستيراد من أصل {TotalItemsCount} تم العثور عليها.";
        NotifyStickyBarProperties();
    }

    private async Task RefreshDuplicateStateAsync(List<ImportItem> items)
    {
        if (_vaultService == null) { DuplicateDetector.DetectDuplicates(items); return; }
        var websites = await _vaultService.ListWebsitesAsync(includeTrashed: false);
        var logins = await _vaultService.ListAllWebsiteLoginsAsync();
        var apps = await _vaultService.ListAppRecordsAsync(includeTrashed: false);
        var licenses = await _vaultService.ListAllLicensesAsync();
        var accounts = await _vaultService.ListAllAppAccountsAsync();
        var secrets = await _vaultService.ListAllAppSecretsAsync();
        var notes = await _vaultService.ListSecureNotesAsync();
        DuplicateDetector.DetectDuplicates(items, websites, logins, apps, licenses, accounts, secrets, notes);
    }

    private void ApplyFilter()
    {
        DisplayedItems.Clear();
        IEnumerable<ImportItemViewModel> filtered = _activeFilter switch
        {
            "Websites" => _allItems.Where(i => i.ItemType == ImportItemType.Website || i.ItemType == ImportItemType.WebsiteLogin),
            "Apps" => _allItems.Where(i => i.ItemType == ImportItemType.Application || i.ItemType == ImportItemType.AppAccount),
            "Licenses" => _allItems.Where(i => i.ItemType == ImportItemType.LicenseEntry),
            "Notes" => _allItems.Where(i => i.ItemType == ImportItemType.SecureNote),
            "Duplicates" => _allItems.Where(i => i.IsDuplicate),
            "NeedsReview" => _allItems.Where(i => i.NeedsReview),
            _ => _allItems
        };

        foreach (var item in filtered.OrderBy(i => i.GroupDisplay).ThenBy(i => i.ParentName).ThenBy(i => i.ItemType).ThenBy(i => i.DisplayTitle))
        {
            DisplayedItems.Add(item);
        }
    }

    private void SelectAll()
    {
        foreach (var item in DisplayedItems)
        {
            if (item.IsValid && !item.IsDuplicate && !item.NeedsReview) item.IsSelected = true;
        }
    }

    private void DeselectAll()
    {
        foreach (var item in DisplayedItems)
        {
            item.IsSelected = false;
        }
    }

    private void DownloadTemplate()
    {
        var dialog = new SaveFileDialog
        {
            Title = "حفظ نموذج CSV القياسي",
            FileName = "KeyHaven_Canonical_Import_Template.csv",
            Filter = "ملفات CSV (*.csv)|*.csv|كل الملفات (*.*)|*.*",
            DefaultExt = "csv"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var content = string.Join(",", CanonicalCsvSchema.Headers) + "\n" +
                              "Website,,,Google,https://google.com,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,\n" +
                              "WebsiteLogin,,,Google,https://google.com,,Personal,myuser,user@gmail.com,MySecretPassword123,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,,";
                File.WriteAllText(dialog.FileName, content, Encoding.UTF8);
                StatusMessage = "تم حفظ النموذج القياسي بنجاح.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"فشل حفظ النموذج: {ex.Message}";
            }
        }
    }

    private static readonly SemaphoreSlim ImportSaveGate = new(1, 1);

    public async Task ExecuteImportAsync()
    {
        if (_vaultService == null)
        {
            StatusMessage = "الخزنة غير متاحة للاستيراد.";
            return;
        }

        if (IsImporting || IsLoading) return;
        var itemsToImport = _allItems.Where(i => i.IsSelected && i.IsValid && !i.IsDuplicate && !i.NeedsReview).ToList();
        if (itemsToImport.Count == 0)
        {
            StatusMessage = "لم يتم تحديد أي عناصر صالحة للاستيراد.";
            return;
        }

        IsImporting = true;
        StatusMessage = "جارٍ تشفير وحفظ السجلات في الخزنة بأمان...";

        int imported = 0;
        ImportedCount = 0;
        IsImportCompleted = false;
        await ImportSaveGate.WaitAsync();
        try
        {
            await RefreshDuplicateStateAsync(_allItems.Select(i => i.Model).ToList());
            itemsToImport = itemsToImport.Where(i => i.Model.IsSelectedForImport && i.IsValid && !i.IsDuplicate && !i.NeedsReview).ToList();
            if (itemsToImport.Count == 0)
            {
                StatusMessage = "لا توجد سجلات جديدة جاهزة للحفظ؛ تم استبعاد المكرر وما يحتاج مراجعة.";
                return;
            }
            var now = DateTimeOffset.UtcNow;

            var siteMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var appMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var parent in _allItems.Where(i => i.Model.ExistingItemId != null))
            {
                var map = parent.ItemType == ImportItemType.Website ? siteMap : appMap;
                map[parent.TempId.ToString()] = parent.Model.ExistingItemId!;
            }

            var parentModels = _allItems.Select(i => i.Model).Where(i => i.ItemType is ImportItemType.Website or ImportItemType.Application)
                .GroupBy(i => i.TempId).ToDictionary(g => g.Key, g => g.First());
            string AppIdentity(string name, string vendor) => "app:" + DuplicateDetector.NormalizeName(vendor) + ":" + DuplicateDetector.NormalizeName(name);
            string SiteIdentity(string name, string url) => "web:" + DuplicateDetector.NormalizeName(name) + ":" + DuplicateDetector.NormalizeUrl(url);
            async Task<string> ResolveApplicationAsync(ImportItemViewModel child)
            {
                if (child.Model.ExistingParentId != null) return child.Model.ExistingParentId;
                if (child.ParentTempId.HasValue && appMap.TryGetValue(child.ParentTempId.Value.ToString(), out var known)) return known;
                var parent = child.ParentTempId.HasValue ? parentModels.GetValueOrDefault(child.ParentTempId.Value) : null;
                string name = parent?.DisplayTitle ?? child.ParentName;
                string vendor = parent?.Vendor ?? child.Model.Vendor;
                if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("اسم البرنامج مطلوب قبل الحفظ.");
                string identity = AppIdentity(name, vendor);
                if (appMap.TryGetValue(identity, out known)) return known;
                var app = new AppRecord(Guid.NewGuid().ToString("N"), name, vendor, "", Services.LocalizationService.T("Imported", "مستورد"), parent?.Url ?? "", "", "",
                    parent?.Notes ?? "", Array.Empty<string>(), false, now, now, null);
                await _vaultService.SaveAppRecordAsync(app);
                appMap[identity] = app.Id;
                if (child.ParentTempId.HasValue) appMap[child.ParentTempId.Value.ToString()] = app.Id;
                imported++;
                return app.Id;
            }
            async Task<string> ResolveWebsiteAsync(ImportItemViewModel child)
            {
                if (child.Model.ExistingParentId != null) return child.Model.ExistingParentId;
                if (child.ParentTempId.HasValue && siteMap.TryGetValue(child.ParentTempId.Value.ToString(), out var known)) return known;
                var parent = child.ParentTempId.HasValue ? parentModels.GetValueOrDefault(child.ParentTempId.Value) : null;
                string name = parent?.DisplayTitle ?? child.ParentName;
                string url = parent?.Url ?? child.Url;
                if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("اسم الموقع مطلوب قبل الحفظ.");
                string identity = SiteIdentity(name, url);
                if (siteMap.TryGetValue(identity, out known)) return known;
                var site = new Website(Guid.NewGuid().ToString("N"), name, url, Array.Empty<string>(), parent?.Notes ?? "",
                    Array.Empty<string>(), false, now, now, null);
                await _vaultService.SaveWebsiteAsync(site);
                siteMap[identity] = site.Id;
                if (child.ParentTempId.HasValue) siteMap[child.ParentTempId.Value.ToString()] = site.Id;
                imported++;
                return site.Id;
            }

            // 1. Import Websites parents
            foreach (var item in itemsToImport.Where(i => i.ItemType == ImportItemType.Website))
            {
                var site = new Website(
                    Guid.NewGuid().ToString("N"),
                    item.DisplayTitle,
                    item.Url,
                    Array.Empty<string>(),
                    item.Notes,
                    Array.Empty<string>(),
                    false,
                    now,
                    now,
                    null
                );
                await _vaultService.SaveWebsiteAsync(site);
                siteMap[SiteIdentity(item.DisplayTitle, item.Url)] = site.Id;
                siteMap[item.TempId.ToString()] = site.Id;
                imported++;
            }

            // 2. Import WebsiteLogins
            foreach (var item in itemsToImport.Where(i => i.ItemType == ImportItemType.WebsiteLogin))
            {
                string websiteId = await ResolveWebsiteAsync(item);

                var login = new WebsiteLogin(
                    Guid.NewGuid().ToString("N"),
                    websiteId,
                    !string.IsNullOrWhiteSpace(item.DisplayTitle) ? item.DisplayTitle : "حساب مستورد",
                    !string.IsNullOrWhiteSpace(item.Model.Email) ? item.Model.Email : (item.UsernameOrEmail.Contains('@', StringComparison.Ordinal) ? item.UsernameOrEmail : string.Empty),
                    !string.IsNullOrWhiteSpace(item.Model.Username) ? item.Model.Username : item.UsernameOrEmail,
                    item.Model.PrimarySecret,
                    item.Model.AccountId,
                    item.Model.TotpSecret,
                    item.Model.RecoveryCodes,
                    item.Notes,
                    false,
                    now,
                    now
                );
                await _vaultService.SaveWebsiteLoginAsync(login);
                imported++;
            }

            // 3. Import Applications parents
            foreach (var item in itemsToImport.Where(i => i.ItemType == ImportItemType.Application))
            {
                var app = new AppRecord(
                    Guid.NewGuid().ToString("N"),
                    item.DisplayTitle,
                    item.Model.Vendor,
                    string.Empty,
                    Services.LocalizationService.T("Imported", "مستورد"),
                    item.Url,
                    string.Empty,
                    string.Empty,
                    item.Notes,
                    Array.Empty<string>(),
                    false,
                    now,
                    now,
                    null
                );
                await _vaultService.SaveAppRecordAsync(app);
                appMap[AppIdentity(item.DisplayTitle, item.Model.Vendor)] = app.Id;
                appMap[item.TempId.ToString()] = app.Id;
                imported++;
            }

            // 4. Import AppAccounts
            foreach (var item in itemsToImport.Where(i => i.ItemType == ImportItemType.AppAccount))
            {
                string appId = await ResolveApplicationAsync(item);

                var account = new AppAccount(
                    Guid.NewGuid().ToString("N"),
                    appId,
                    item.DisplayTitle,
                    !string.IsNullOrWhiteSpace(item.Model.Email) ? item.Model.Email : (item.UsernameOrEmail.Contains('@', StringComparison.Ordinal) ? item.UsernameOrEmail : string.Empty),
                    !string.IsNullOrWhiteSpace(item.Model.Username) ? item.Model.Username : item.UsernameOrEmail,
                    item.Model.PrimarySecret,
                    item.Model.AccountId,
                    item.Model.CustomerId,
                    item.Notes,
                    now,
                    now,
                    item.Model.TotpSecret,
                    item.Model.RecoveryCodes
                );
                await _vaultService.SaveAppAccountAsync(account);
                imported++;
            }

            // 5. Import LicenseEntries
            foreach (var item in itemsToImport.Where(i => i.ItemType == ImportItemType.LicenseEntry))
            {
                string appId = await ResolveApplicationAsync(item);

                var lic = new LicenseEntry(
                    Guid.NewGuid().ToString("N"),
                    appId,
                    string.IsNullOrEmpty(item.Model.Serial) && string.IsNullOrEmpty(item.Model.ActivationCode) ? item.Model.PrimarySecret : item.Model.Serial,
                    item.Model.ActivationCode,
                    item.LicenseType,
                    !string.IsNullOrEmpty(item.UsernameOrEmail) ? LicenseStatus.Assigned : LicenseStatus.Available,
                    string.Empty,
                    item.UsernameOrEmail,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    1,
                    1,
                    1,
                    now,
                    now,
                    null,
                    item.Notes,
                    now,
                    now,
                    item.Model.RegisteredEmail ?? (!string.IsNullOrEmpty(item.UsernameOrEmail) ? item.UsernameOrEmail : null),
                    item.Model.EmailRequirement,
                    item.Model.Version,
                    item.Model.Edition
                );
                await _vaultService.SaveLicenseEntryAsync(lic);
                imported++;
            }

            // 6. Import AppSecrets
            foreach (var item in itemsToImport.Where(i => i.ItemType == ImportItemType.AppSecret))
            {
                string appId = await ResolveApplicationAsync(item);

                var sec = new AppSecret(
                    Guid.NewGuid().ToString("N"),
                    appId,
                    item.DisplayTitle,
                    !string.IsNullOrEmpty(item.Subtitle) ? item.Subtitle : "AppSecret",
                    item.Model.PrimarySecret,
                    item.Notes,
                    now,
                    now
                );
                await _vaultService.SaveAppSecretAsync(sec);
                imported++;
            }

            // 6. Import SecureNotes
            foreach (var item in itemsToImport.Where(i => i.ItemType == ImportItemType.SecureNote))
            {
                var note = new SecureNote(
                    Guid.NewGuid().ToString("N"),
                    item.DisplayTitle,
                    string.IsNullOrWhiteSpace(item.Subtitle) ? Services.LocalizationService.T("Note / Secret", "ملاحظة / سر") : item.Subtitle,
                    item.Model.PrimarySecret,
                    "محلي",
                    item.Notes,
                    Array.Empty<string>(),
                    false,
                    now,
                    now,
                    null
                );
                await _vaultService.SaveSecureNoteAsync(note);
                imported++;
            }

            await RefreshDuplicateStateAsync(_allItems.Select(i => i.Model).ToList());
            ImportedCount = imported;
            IsImportCompleted = true;
            ImportProgress = 100;
            SourceCleanupRecommended = true;
            StatusMessage = $"اكتمل الاستيراد بنجاح! تم حفظ وتشفير {imported} سجلاً في الخزنة.";
            NotifyStickyBarProperties();
        }
        catch (Exception)
        {
            ImportedCount = imported;
            StatusMessage = $"توقف الاستيراد بعد حفظ {imported:N0} سجلاً. أعد تحميل الملفات لإعادة فحص المكرر قبل المتابعة.";
        }
        finally
        {
            ImportSaveGate.Release();
            var refreshed = _allItems.Select(i => new ImportItemViewModel(i.Model)).ToList();
            _allItems.Clear(); _allItems.AddRange(refreshed);
            ValidItemsCount = _allItems.Count(i => i.IsValid && !i.IsDuplicate && !i.NeedsReview);
            DuplicatesCount = _allItems.Count(i => i.IsDuplicate); NeedsReviewCount = _allItems.Count(i => i.NeedsReview);
            ApplyFilter();
            IsImporting = false;
            NotifyStickyBarProperties();
        }
    }

    private async Task ExportAsync()
    {
        if (_vaultService == null) return;

        string filter = SelectedExportFormat switch
        {
            ExportFormat.Xlsx => "Excel Spreadsheet (*.xlsx)|*.xlsx",
            ExportFormat.CanonicalCsv => "CSV File (*.csv)|*.csv",
            ExportFormat.Json => "JSON File (*.json)|*.json",
            ExportFormat.Xml => "XML File (*.xml)|*.xml",
            ExportFormat.Html => "HTML Web Report (*.html)|*.html",
            ExportFormat.Txt => "Text Report (*.txt)|*.txt",
            _ => "All Files (*.*)|*.*"
        };

        string defExt = SelectedExportFormat switch
        {
            ExportFormat.Xlsx => "xlsx",
            ExportFormat.CanonicalCsv => "csv",
            ExportFormat.Json => "json",
            ExportFormat.Xml => "xml",
            ExportFormat.Html => "html",
            ExportFormat.Txt => "txt",
            _ => "dat"
        };

        var dialog = new SaveFileDialog
        {
            Title = $"تصدير بيانات الخزنة ({SelectedExportFormat})",
            FileName = $"KeyHaven_Vault_Export_{DateTime.UtcNow:yyyyMMdd_HHmm}.{defExt}",
            Filter = filter,
            DefaultExt = defExt
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                IsExporting = true;
                ExportStatusMessage = "جارٍ تجهيز وتشفير بيانات التصدير...";

                var data = await LoadVaultExportDataAsync();
                byte[] bytes = await VaultExportService.ExportAsync(data, SelectedExportFormat, ExportIncludeSensitive);
                await File.WriteAllBytesAsync(dialog.FileName, bytes);

                ExportStatusMessage = $"✅ تم تصدير البيانات بنجاح إلى: {Path.GetFileName(dialog.FileName)}";
            }
            catch (Exception ex)
            {
                ExportStatusMessage = $"❌ خطأ في التصدير: {ex.Message}";
            }
            finally
            {
                IsExporting = false;
            }
        }
    }

    private async Task ExportCleanupWorkbookAsync()
    {
        if (_vaultService == null) return;

        var dialog = new SaveFileDialog
        {
            Title = "تصدير جدول المراجعة والتنظيف الشامل (Excel Cleanup Workbook)",
            FileName = $"KeyHaven_Cleanup_Review_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            DefaultExt = "xlsx"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                IsExporting = true;
                ExportStatusMessage = "جارٍ بناء مصنف المراجعة المتقدم (13 ورقة عمل)...";

                var data = await LoadVaultExportDataAsync();
                var rejectedList = RejectedRecords.ToList();
                byte[] bytes = CleanupWorkbookBuilder.BuildWorkbook(
                    data.Websites,
                    data.Logins,
                    data.Apps,
                    data.AppAccounts,
                    data.AppVersions,
                    data.Licenses,
                    data.Notes,
                    data.Documents,
                    rejectedList,
                    ExportIncludeSensitive
                );

                await File.WriteAllBytesAsync(dialog.FileName, bytes);
                ExportStatusMessage = $"✅ تم إنشاء جدول المراجعة والتنظيف بنجاح: {Path.GetFileName(dialog.FileName)}";
            }
            catch (Exception ex)
            {
                ExportStatusMessage = $"❌ خطأ في بناء الجدول: {ex.Message}";
            }
            finally
            {
                IsExporting = false;
            }
        }
    }

    private async Task<VaultExportData> LoadVaultExportDataAsync(CancellationToken ct = default)
    {
        if (_vaultService == null)
        {
            return new VaultExportData(
                Array.Empty<Website>(),
                Array.Empty<WebsiteLogin>(),
                Array.Empty<AppRecord>(),
                Array.Empty<AppAccount>(),
                Array.Empty<AppVersion>(),
                Array.Empty<LicenseEntry>(),
                Array.Empty<SecureNote>(),
                Array.Empty<VaultDocument>()
            );
        }

        var websites = await _vaultService.ListWebsitesAsync(false, ct);
        var logins = await _vaultService.ListAllWebsiteLoginsAsync(ct);
        var apps = await _vaultService.ListAppRecordsAsync(false, ct);
        var accounts = await _vaultService.ListAllAppAccountsAsync(ct);
        var licenses = await _vaultService.ListAllLicensesAsync(ct);
        var secrets = await _vaultService.ListAllAppSecretsAsync(ct);
        var notes = await _vaultService.ListSecureNotesAsync(false, ct);

        return new VaultExportData(
            websites,
            logins,
            apps,
            accounts,
            Array.Empty<AppVersion>(),
            licenses,
            notes,
            Array.Empty<VaultDocument>(),
            secrets
        );
    }
}
