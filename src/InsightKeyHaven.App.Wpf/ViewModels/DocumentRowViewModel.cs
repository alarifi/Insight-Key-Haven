using System;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class DocumentRowViewModel : ViewModelBase
{
    private readonly VaultDocument _doc;

    public string Id => _doc.Id;
    public string Title => _doc.Title;
    public string FileName => _doc.FileName;
    public string FileExtension => _doc.FileExtension;
    public long FileSizeBytes => _doc.FileSizeBytes;
    public string Category => _doc.Category;
    public string Notes => _doc.Notes;
    public IReadOnlyList<string> Tags => _doc.Tags;
    public bool IsFavorite => _doc.IsFavorite;
    public bool IsActive => !_doc.DeletedAt.HasValue;

    public string DisplayName => !string.IsNullOrWhiteSpace(Title) ? Title : FileName;
    public string FileSizeFormatted => FormatBytes(FileSizeBytes);
    public string CreatedAtFormatted => _doc.CreatedAt.ToLocalTime().ToString("yyyy/MM/dd", System.Globalization.CultureInfo.InvariantCulture);
    public string TagsDisplay => Tags != null && Tags.Count > 0 ? string.Join(" ", Tags) : string.Empty;

    public DocumentRowViewModel(VaultDocument doc)
    {
        _doc = doc ?? throw new ArgumentNullException(nameof(doc));
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return Services.LocalizationService.T($"{bytes} B", $"{bytes} بايت");
        if (bytes < 1024 * 1024) return Services.LocalizationService.T($"{bytes / 1024.0:F1} KB", $"{bytes / 1024.0:F1} ك.ب");
        return Services.LocalizationService.T($"{bytes / (1024.0 * 1024.0):F2} MB", $"{bytes / (1024.0 * 1024.0):F2} م.ب");
    }
}
