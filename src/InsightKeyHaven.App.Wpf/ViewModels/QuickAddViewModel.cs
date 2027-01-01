using System;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public enum QuickAddType { Website, WebsiteLogin, Application, License, SecureNote }

public class QuickAddViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;
    private readonly Action? _onSaved;

    private QuickAddType _selectedType = QuickAddType.Website;
    public QuickAddType SelectedType { get => _selectedType; set => SetProperty(ref _selectedType, value); }
    public int SelectedIndex { get => (int)_selectedType; set { if (SetProperty(ref _selectedType, (QuickAddType)value)) OnPropertyChanged(nameof(SelectedType)); } }

        public string ItemName { get; set; } = string.Empty;
    public string ItemValue { get; set; } = string.Empty;

    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    public QuickAddViewModel() { SaveCommand = new RelayCommand(() => { }); CancelCommand = new RelayCommand(() => { }); }

    public QuickAddViewModel(VaultService vaultService, Action onSaved, Action onCancelled)
    {
        _vaultService = vaultService;
        _onSaved = onSaved;
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        CancelCommand = new RelayCommand(onCancelled);
    }

    private async Task SaveAsync()
    {
        if (_vaultService == null) return;
        if (string.IsNullOrWhiteSpace(ItemName)) return;
        try
        {
            var now = DateTimeOffset.UtcNow;
            switch (SelectedType)
            {
                case QuickAddType.Website:
                    await _vaultService.SaveWebsiteAsync(new Website(
                        Guid.NewGuid().ToString("N"), ItemName, ItemValue,
                        Array.Empty<string>(), string.Empty, Array.Empty<string>(),
                        false, now, now, null));
                    break;
                case QuickAddType.Application:
                    await _vaultService.SaveAppRecordAsync(new AppRecord(
                        Guid.NewGuid().ToString("N"), ItemName, ItemValue,
                        string.Empty, string.Empty, string.Empty, string.Empty,
                        string.Empty, string.Empty, Array.Empty<string>(), false, now, now, null));
                    break;
                case QuickAddType.SecureNote:
                    await _vaultService.SaveSecureNoteAsync(new SecureNote(
                        Guid.NewGuid().ToString("N"), ItemName, "Generic",
                        ItemValue, string.Empty, string.Empty,
                        Array.Empty<string>(), false, now, now, null));
                    break;
            }
            _onSaved?.Invoke();
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"QuickAdd error: {ex}"); }
    }

    public override void ClearSensitiveData()
    {
        ItemValue = string.Empty;
    }
}


