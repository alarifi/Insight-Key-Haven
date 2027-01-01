using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;
using Microsoft.Win32;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class DocumentsViewModel : ViewModelBase
{
    private readonly VaultService _vaultService;
    private readonly List<DocumentRowViewModel> _allDocuments = new();

    public ObservableCollection<DocumentRowViewModel> Items { get; } = new();
    public ObservableCollection<string> AvailableTags { get; } = new();

    public bool HasItems => Items.Count > 0;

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

    private static string AllTagLabel => Services.LocalizationService.T("All", "الكل");
    private string? _selectedTag = AllTagLabel;
    public string? SelectedTag
    {
        get => _selectedTag;
        set
        {
            if (SetProperty(ref _selectedTag, value))
            {
                ApplyFilter();
            }
        }
    }

    private DocumentRowViewModel? _selectedItem;
    public DocumentRowViewModel? SelectedItem
    {
        get => _selectedItem;
        set => SetProperty(ref _selectedItem, value);
    }

    private string _statusMessage = string.Empty;
    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public ICommand AddDocumentCommand { get; }
    public ICommand ExportDocumentCommand { get; }
    public ICommand DeleteDocumentCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand ClearSearchCommand { get; }
    public ICommand SelectTagCommand { get; }

    // Designer Constructor
    public DocumentsViewModel()
    {
        _vaultService = null!;
        AddDocumentCommand = new RelayCommand(() => { });
        ExportDocumentCommand = new RelayCommand<DocumentRowViewModel>(_ => { });
        DeleteDocumentCommand = new RelayCommand<DocumentRowViewModel>(_ => { });
        ToggleFavoriteCommand = new RelayCommand<DocumentRowViewModel>(_ => { });
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
        SelectTagCommand = new RelayCommand<string>(t => SelectedTag = t);
    }

    public DocumentsViewModel(VaultService vaultService)
    {
        _vaultService = vaultService ?? throw new ArgumentNullException(nameof(vaultService));

        AddDocumentCommand = new AsyncRelayCommand(AddDocumentAsync);
        ExportDocumentCommand = new AsyncRelayCommand<DocumentRowViewModel>(ExportDocumentAsync);
        DeleteDocumentCommand = new AsyncRelayCommand<DocumentRowViewModel>(DeleteDocumentAsync);
        ToggleFavoriteCommand = new AsyncRelayCommand<DocumentRowViewModel>(ToggleFavoriteAsync);
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
        SelectTagCommand = new RelayCommand<string>(t => SelectedTag = t ?? AllTagLabel);
    }

    public async Task LoadAsync()
    {
        if (_vaultService == null) return;
        _allDocuments.Clear();
        var docs = await _vaultService.ListDocumentsAsync(false);
        foreach (var doc in docs)
        {
            _allDocuments.Add(new DocumentRowViewModel(doc));
        }

        UpdateAvailableTags();
        ApplyFilter();
    }

    private void UpdateAvailableTags()
    {
        AvailableTags.Clear();
        AvailableTags.Add(AllTagLabel);

        var tags = _allDocuments
            .Where(d => d.Tags != null)
            .SelectMany(d => d.Tags)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t);

        foreach (var tag in tags)
        {
            AvailableTags.Add(tag);
        }
    }

    private void ApplyFilter()
    {
        Items.Clear();
        var query = _searchText?.Trim() ?? string.Empty;
        var tagFilter = SelectedTag;

        var filtered = _allDocuments.AsEnumerable();

        if (!string.IsNullOrEmpty(tagFilter) && tagFilter != AllTagLabel)
        {
            filtered = filtered.Where(d =>
                d.Tags != null && d.Tags.Any(t => string.Equals(t, tagFilter, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrEmpty(query))
        {
            filtered = filtered.Where(d =>
                (!string.IsNullOrEmpty(d.DisplayName) && d.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(d.FileName) && d.FileName.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(d.Category) && d.Category.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(d.Notes) && d.Notes.Contains(query, StringComparison.OrdinalIgnoreCase)));
        }

        foreach (var item in filtered)
        {
            Items.Add(item);
        }

        OnPropertyChanged(nameof(HasItems));
    }

    private async Task AddDocumentAsync()
    {
        if (_vaultService == null) return;

        var dialog = new OpenFileDialog
        {
            Title = "اختيار ملف لتشفيره وتخزينه بالخزنة",
            Filter = "جميع الملفات المدعومة (*.pdf;*.txt;*.key;*.lic;*.pem;*.crt;*.png;*.jpg;*.zip)|*.pdf;*.txt;*.key;*.lic;*.pem;*.crt;*.png;*.jpg;*.zip|مستندات PDF (*.pdf)|*.pdf|شهادات ومفاتيح (*.key;*.lic;*.pem;*.crt)|*.key;*.lic;*.pem;*.crt|ملفات نصية (*.txt)|*.txt|كل الملفات (*.*)|*.*",
            Multiselect = false
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var filePath = dialog.FileName;
                var fileInfo = new FileInfo(filePath);
                if (fileInfo.Length > 20 * 1024 * 1024) // 20 MB safety limit
                {
                    StatusMessage = "حجم الملف يتجاوز الحد الأقصى المسموح (20 ميجابايت).";
                    return;
                }

                var bytes = await File.ReadAllBytesAsync(filePath);
                var ext = Path.GetExtension(filePath).ToLowerInvariant();
                var category = ext switch
                {
                    ".pdf" => Services.LocalizationService.T("PDF Document", "مستند PDF"),
                    ".key" or ".pem" or ".crt" or ".cer" => Services.LocalizationService.T("Security Key / Certificate", "شهادة / مفتاح أمني"),
                    ".lic" => Services.LocalizationService.T("License File", "ملف ترخيص"),
                    ".png" or ".jpg" or ".jpeg" => Services.LocalizationService.T("ID / Document Image", "صورة هوية / مستند"),
                    ".txt" or ".md" => Services.LocalizationService.T("Text Note", "ملاحظة نصية"),
                    _ => Services.LocalizationService.T("General Document", "مستند عام")
                };

                var defaultTag = ext switch
                {
                    ".pdf" => Services.LocalizationService.T("#Documents", "#وثائق"),
                    ".key" or ".pem" or ".crt" => Services.LocalizationService.T("#Keys", "#مفاتيح"),
                    ".lic" => Services.LocalizationService.T("#Licenses", "#تراخيص"),
                    _ => Services.LocalizationService.T("#Document", "#مستند")
                };

                var now = DateTimeOffset.UtcNow;
                var doc = new VaultDocument(
                    Guid.NewGuid().ToString("N"),
                    Path.GetFileNameWithoutExtension(filePath),
                    Path.GetFileName(filePath),
                    ext,
                    bytes.Length,
                    category,
                    string.Empty,
                    new[] { defaultTag },
                    false,
                    now,
                    now,
                    null);

                await _vaultService.SaveDocumentAsync(doc, bytes);
                StatusMessage = $"تم تشفير وحفظ {doc.FileName} بنجاح في الخزنة.";
                await LoadAsync();
            }
            catch (Exception ex)
            {
                StatusMessage = $"فشل حفظ المستند: {ex.Message}";
            }
        }
    }

    private async Task ExportDocumentAsync(DocumentRowViewModel? item)
    {
        if (_vaultService == null || item == null) return;

        try
        {
            var content = await _vaultService.GetDocumentContentAsync(item.Id);
            if (content == null || content.Length == 0)
            {
                StatusMessage = "تعذر استرجاع محتوى المستند المشفر.";
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "تصدير المستند وفك تشفيره بأمان",
                FileName = item.FileName,
                Filter = $"نوع الملف (*{item.FileExtension})|*{item.FileExtension}|كل الملفات (*.*)|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                await File.WriteAllBytesAsync(dialog.FileName, content);
                StatusMessage = $"تم تصدير {item.FileName} بنجاح.";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"خطأ أثناء تصدير المستند: {ex.Message}";
        }
    }

    private async Task DeleteDocumentAsync(DocumentRowViewModel? item)
    {
        if (_vaultService == null || item == null) return;

        try
        {
            await _vaultService.SoftDeleteAsync(item.Id);
            StatusMessage = $"تم نقل {item.DisplayName} إلى سلة المحذوفات.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"خطأ أثناء الحذف: {ex.Message}";
        }
    }

    private async Task ToggleFavoriteAsync(DocumentRowViewModel? item)
    {
        if (_vaultService == null || item == null) return;

        try
        {
            await _vaultService.SetFavoriteAsync(item.Id, !item.IsFavorite);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"خطأ في تحديث المفضلة: {ex.Message}";
        }
    }
}
