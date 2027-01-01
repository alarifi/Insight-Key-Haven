using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class PaymentCardRowViewModel : ViewModelBase
{
    private readonly PaymentCard _card;
    private readonly ClipboardService? _clipboard;

    public string Id => _card.Id;
    public string Label => _card.Label;
    public string CardholderName => _card.CardholderName;
    public string CardNumber => _card.CardNumber;
    public string ExpiryDisplay => $"{_card.ExpiryMonth}/{_card.ExpiryYear}";
    public string ExpiryMonth => _card.ExpiryMonth;
    public string ExpiryYear => _card.ExpiryYear;
    public string Cvv => _card.Cvv;
    public string Brand => string.IsNullOrWhiteSpace(_card.Brand) ? "بطاقة" : _card.Brand;
    public string BankName => _card.BankName;
    public string Notes => _card.Notes;
    public bool IsFavorite => _card.IsFavorite;

    public string MaskedNumber
    {
        get
        {
            var digits = new string((_card.CardNumber ?? string.Empty).Where(char.IsDigit).ToArray());
            if (digits.Length >= 4)
            {
                return $"•••• •••• •••• {digits[^4..]}";
            }
            return "•••• •••• •••• ••••";
        }
    }

    private bool _isRevealed;
    public bool IsRevealed
    {
        get => _isRevealed;
        set
        {
            if (SetProperty(ref _isRevealed, value))
            {
                OnPropertyChanged(nameof(DisplayedNumber));
                OnPropertyChanged(nameof(DisplayedCvv));
            }
        }
    }

    public string DisplayedNumber => IsRevealed ? FormatCardNumber(_card.CardNumber) : MaskedNumber;
    public string DisplayedCvv => IsRevealed ? _card.Cvv : "•••";

    public ICommand ToggleRevealCommand { get; }
    public ICommand CopyNumberCommand { get; }
    public ICommand CopyCvvCommand { get; }
    public ICommand CopyExpiryCommand { get; }

    public PaymentCardRowViewModel(PaymentCard card, ClipboardService? clipboard)
    {
        _card = card ?? throw new ArgumentNullException(nameof(card));
        _clipboard = clipboard;
        ToggleRevealCommand = new RelayCommand(() => IsRevealed = !IsRevealed);
        CopyNumberCommand = new RelayCommand(() => _clipboard?.CopySecure(_card.CardNumber, 30, "رقم البطاقة"));
        CopyCvvCommand = new RelayCommand(() => _clipboard?.CopySecure(_card.Cvv, 20, "رمز CVV"));
        CopyExpiryCommand = new RelayCommand(() => _clipboard?.CopySecure(ExpiryDisplay, 30, "تاريخ الانتهاء"));
    }

    private static string FormatCardNumber(string raw)
    {
        var digits = new string((raw ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.Length == 0) return raw ?? string.Empty;
        return string.Join(" ", Enumerable.Range(0, (digits.Length + 3) / 4)
            .Select(i => digits.Substring(i * 4, Math.Min(4, digits.Length - i * 4))));
    }

    public override void ClearSensitiveData() => IsRevealed = false;
}

public class PaymentCardListViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;
    private readonly ClipboardService? _clipboard;
    private readonly List<PaymentCardRowViewModel> _allCards = new();

    public ObservableRangeCollection<PaymentCardRowViewModel> Items { get; } = new();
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

    // Modal state for Add / Edit
    private bool _showCardModal;
    public bool ShowCardModal { get => _showCardModal; set => SetProperty(ref _showCardModal, value); }
    private string _upgradeNotice = string.Empty;
    public string UpgradeNotice { get => _upgradeNotice; set => SetProperty(ref _upgradeNotice, value); }
    private string? _editingCardId;

    private string _editLabel = string.Empty;
    public string EditLabel { get => _editLabel; set => SetProperty(ref _editLabel, value); }
    private string _editCardholderName = string.Empty;
    public string EditCardholderName { get => _editCardholderName; set => SetProperty(ref _editCardholderName, value); }
    private string _editCardNumber = string.Empty;
    public string EditCardNumber { get => _editCardNumber; set => SetProperty(ref _editCardNumber, value); }
    private string _editExpiryMonth = "01";
    public string EditExpiryMonth { get => _editExpiryMonth; set => SetProperty(ref _editExpiryMonth, value); }
    private string _editExpiryYear = "2028";
    public string EditExpiryYear { get => _editExpiryYear; set => SetProperty(ref _editExpiryYear, value); }
    private string _editCvv = string.Empty;
    public string EditCvv { get => _editCvv; set => SetProperty(ref _editCvv, value); }
    private string _editBrand = "Visa";
    public string EditBrand { get => _editBrand; set => SetProperty(ref _editBrand, value); }
    private string _editBankName = string.Empty;
    public string EditBankName { get => _editBankName; set => SetProperty(ref _editBankName, value); }
    private string _editNotes = string.Empty;
    public string EditNotes { get => _editNotes; set => SetProperty(ref _editNotes, value); }

    public ICommand AddCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand SaveModalCommand { get; }
    public ICommand CancelModalCommand { get; }
    public ICommand ClearSearchCommand { get; }

    public PaymentCardListViewModel()
    {
        AddCommand = new RelayCommand(() => { });
        EditCommand = new RelayCommand<PaymentCardRowViewModel>(_ => { });
        DeleteCommand = new RelayCommand<PaymentCardRowViewModel>(_ => { });
        SaveModalCommand = new RelayCommand(() => { });
        CancelModalCommand = new RelayCommand(() => { });
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
    }

    public PaymentCardListViewModel(VaultService vaultService, ClipboardService? clipboard = null)
    {
        _vaultService = vaultService;
        _clipboard = clipboard;

        AddCommand = new RelayCommand(OpenAddModal);
        EditCommand = new RelayCommand<PaymentCardRowViewModel>(OpenEditModal);
        DeleteCommand = new AsyncRelayCommand<PaymentCardRowViewModel>(async (item, ct) =>
        {
            if (item != null && _vaultService != null)
            {
                await _vaultService.SoftDeleteAsync(item.Id, ct);
                await LoadAsync();
            }
        });
        SaveModalCommand = new AsyncRelayCommand(SaveModalAsync);
        CancelModalCommand = new RelayCommand(() => ShowCardModal = false);
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
    }

    public async Task LoadAsync()
    {
        if (_vaultService == null) return;
        _allCards.Clear();
        var cards = await _vaultService.ListPaymentCardsAsync(false);
        foreach (var c in cards)
        {
            _allCards.Add(new PaymentCardRowViewModel(c, _clipboard));
        }
        ApplyFilter();
    }

    private void OpenAddModal()
    {
        if (!LicenseManagerService.Default.CanUsePaymentCards)
        {
            UpgradeNotice = "ميزة البطاقات البنكية متاحة في النسخة الاحترافية (Pro). يمكنك تفعيل الترخيص من الإعدادات.";
            System.Windows.MessageBox.Show(
                "Payment Cards are a Pro feature. Activate your Pro license in Settings -> About & Licensing to add payment cards.",
                "Insight KeyHaven — Pro Feature",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
            return;
        }
        UpgradeNotice = string.Empty;
        _editingCardId = null;
        EditLabel = string.Empty;
        EditCardholderName = string.Empty;
        EditCardNumber = string.Empty;
        EditExpiryMonth = "01";
        EditExpiryYear = "2028";
        EditCvv = string.Empty;
        EditBrand = "Visa";
        EditBankName = string.Empty;
        EditNotes = string.Empty;
        ShowCardModal = true;
    }

    private void OpenEditModal(PaymentCardRowViewModel? row)
    {
        if (row == null) return;
        _editingCardId = row.Id;
        EditLabel = row.Label;
        EditCardholderName = row.CardholderName;
        EditCardNumber = row.CardNumber;
        EditExpiryMonth = row.ExpiryMonth;
        EditExpiryYear = row.ExpiryYear;
        EditCvv = row.Cvv;
        EditBrand = row.Brand;
        EditBankName = row.BankName;
        EditNotes = row.Notes;
        ShowCardModal = true;
    }

    private async Task SaveModalAsync()
    {
        if (_vaultService == null || string.IsNullOrWhiteSpace(EditCardNumber)) return;
        var now = DateTimeOffset.UtcNow;
        var label = string.IsNullOrWhiteSpace(EditLabel)
            ? (!string.IsNullOrWhiteSpace(EditBankName) ? $"{EditBrand} • {EditBankName}" : EditBrand)
            : EditLabel.Trim();

        var card = new PaymentCard(
            _editingCardId ?? Guid.NewGuid().ToString("N"),
            label,
            EditCardholderName.Trim(),
            EditCardNumber.Trim(),
            EditExpiryMonth.Trim(),
            EditExpiryYear.Trim(),
            EditCvv.Trim(),
            EditBrand.Trim(),
            EditBankName.Trim(),
            EditNotes.Trim(),
            false,
            now,
            now);

        await _vaultService.SavePaymentCardAsync(card);
        ShowCardModal = false;
        await LoadAsync();
    }

    private void ApplyFilter()
    {
        var q = _searchText?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrEmpty(q)
            ? _allCards
            : _allCards.Where(c =>
                c.Label.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.BankName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.CardholderName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.Brand.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        Items.ReplaceRange(filtered);
        OnPropertyChanged(nameof(HasItems));
    }

    public override void ClearSensitiveData()
    {
        EditCardNumber = string.Empty;
        EditCvv = string.Empty;
        foreach (var c in _allCards) c.ClearSensitiveData();
    }
}
