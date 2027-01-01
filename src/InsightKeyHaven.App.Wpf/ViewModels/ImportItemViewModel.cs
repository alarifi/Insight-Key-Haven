using System;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.ImportExport;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public sealed class ImportItemViewModel : ViewModelBase
{
    private readonly ImportItem _item;
    private bool _isSecretRevealed;
    private bool _isSelected;

    public ImportItem Model => _item;

    public Guid TempId => _item.TempId;
    public Guid? ParentTempId => _item.ParentTempId;
    public ImportItemType ItemType => _item.ItemType;
    public string ParentName => _item.ParentName;
    public string DisplayTitle => _item.DisplayTitle;
    public string Subtitle => _item.Subtitle;
    public string UsernameOrEmail => _item.UsernameOrEmail;
    public string Url => _item.Url;
    public string Notes => _item.Notes;
    public string LicenseType => _item.LicenseType;
    public string SourceFile => _item.SourceFile;
    public string GroupDisplay => _item.ItemType switch
    {
        ImportItemType.Website or ImportItemType.WebsiteLogin => "حسابات المواقع / " + (_item.ItemType == ImportItemType.Website ? DisplayTitle : ParentName),
        ImportItemType.SecureNote => "أسرار وملاحظات",
        _ => (string.IsNullOrWhiteSpace(_item.Vendor) ? "برامج / غير مصنف" : _item.Vendor) + " / " + (_item.ItemType == ImportItemType.Application ? DisplayTitle : ParentName)
    };
    public string StatusDisplay => !IsValid
        ? Services.LocalizationService.T("Invalid", "غير صالح")
        : IsDuplicate
            ? Services.LocalizationService.T("Duplicate — Skipped", "مكرر — مستبعد")
            : NeedsReview
                ? Services.LocalizationService.T("Needs Review", "يحتاج مراجعة")
                : Services.LocalizationService.T("Ready", "جاهز للاستيراد");

    public bool IsValid => _item.IsValid;
    public string? ValidationError => _item.ValidationError;
    public bool NeedsReview => _item.NeedsReview;
    public string? ReviewReason => _item.ReviewReason;
    public bool IsDuplicate => _item.IsDuplicate;
    public string? DuplicateReason => _item.DuplicateReason;

    public string TypeNameAr => _item.ItemType switch
    {
        ImportItemType.Website => Services.LocalizationService.T("Website", "موقع"),
        ImportItemType.WebsiteLogin => Services.LocalizationService.T("Website Login", "حساب موقع"),
        ImportItemType.Application => Services.LocalizationService.T("Application", "تطبيق"),
        ImportItemType.AppAccount => Services.LocalizationService.T("App Account", "حساب تطبيق"),
        ImportItemType.LicenseEntry => Services.LocalizationService.T("License / Key", "ترخيص / مفتاح"),
        ImportItemType.SecureNote => Services.LocalizationService.T("Secure Note", "ملاحظة آمنة"),
        _ => Services.LocalizationService.T("General", "عام")
    };

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (value && (!IsValid || IsDuplicate || NeedsReview)) return;
            if (SetProperty(ref _isSelected, value))
            {
                _item.IsSelectedForImport = value;
            }
        }
    }

    public bool IsSecretRevealed
    {
        get => _isSecretRevealed;
        set
        {
            if (SetProperty(ref _isSecretRevealed, value))
            {
                _item.IsSecretRevealed = value;
                OnPropertyChanged(nameof(SecretDisplay));
            }
        }
    }

    public string SecretDisplay
    {
        get
        {
            if (string.IsNullOrEmpty(_item.PrimarySecret)) return "—";
            return _isSecretRevealed ? _item.PrimarySecret : "••••••••";
        }
    }

    public ICommand ToggleRevealCommand { get; }

    public ImportItemViewModel(ImportItem item)
    {
        _item = item ?? throw new ArgumentNullException(nameof(item));
        _isSelected = item.IsSelectedForImport && item.IsValid && !item.IsDuplicate && !item.NeedsReview;
        item.IsSelectedForImport = _isSelected;
        _isSecretRevealed = item.IsSecretRevealed;

        ToggleRevealCommand = new RelayCommand(() => IsSecretRevealed = !IsSecretRevealed);
    }

    public void SetGlobalReveal(bool reveal)
    {
        IsSecretRevealed = reveal;
    }
}
