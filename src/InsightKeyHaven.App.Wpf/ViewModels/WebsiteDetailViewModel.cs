using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class WebsiteDetailViewModel : ViewModelBase
{
    private readonly VaultService _vaultService;
    private readonly ClipboardService _clipboard;
    private readonly Action _navigateBack;
    
    public string? WebsiteId { get; private set; }
    
    private string _name = string.Empty;
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    
    private string _primaryUrl = string.Empty;
    public string PrimaryUrl { get => _primaryUrl; set => SetProperty(ref _primaryUrl, value); }
    
    private string _notes = string.Empty;
    public string Notes { get => _notes; set => SetProperty(ref _notes, value); }
    
    private string _tags = string.Empty;
    public string Tags { get => _tags; set => SetProperty(ref _tags, value); }
    
    private bool _isFavorite;
    public bool IsFavorite { get => _isFavorite; set => SetProperty(ref _isFavorite, value); }

    // Inline Add Login fields
    private string _newLoginLabel = "حساب جديد";
    public string NewLoginLabel { get => _newLoginLabel; set => SetProperty(ref _newLoginLabel, value); }

    private string _newEmail = string.Empty;
    public string NewEmail { get => _newEmail; set => SetProperty(ref _newEmail, value); }

    private string _newUsername = string.Empty;
    public string NewUsername { get => _newUsername; set => SetProperty(ref _newUsername, value); }

    private string _newPassword = string.Empty;
    public string NewPassword { get => _newPassword; set => SetProperty(ref _newPassword, value); }

    private string _newTotpSecret = string.Empty;
    public string NewTotpSecret { get => _newTotpSecret; set => SetProperty(ref _newTotpSecret, value); }

    private bool _showAddLoginDialog;
    public bool ShowAddLoginDialog { get => _showAddLoginDialog; set => SetProperty(ref _showAddLoginDialog, value); }

    public ObservableCollection<LoginRowViewModel> Logins { get; } = new();

    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand OpenAddLoginCommand { get; }
    public ICommand ConfirmAddLoginCommand { get; }
    public ICommand CancelAddLoginCommand { get; }
    public ICommand DeleteLoginCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand TrashCommand { get; }
    public ICommand RestoreCommand { get; }
    public WebsiteDetailViewModel() : this(null!, null!, () => { }) { }

    public WebsiteDetailViewModel(VaultService vaultService, ClipboardService clipboard, Action navigateBack)
    {
        _vaultService = vaultService;
        _clipboard = clipboard;
        _navigateBack = navigateBack;

        SaveCommand = new AsyncRelayCommand(SaveAsync);
        CancelCommand = new RelayCommand(() => _navigateBack?.Invoke());
        TrashCommand = new AsyncRelayCommand(TrashAsync);
        RestoreCommand = new AsyncRelayCommand(RestoreAsync);
        ToggleFavoriteCommand = new AsyncRelayCommand(ToggleFavoriteAsync);
        
        OpenAddLoginCommand = new RelayCommand(() => { ShowAddLoginDialog = true; });
        CancelAddLoginCommand = new RelayCommand(() => { ShowAddLoginDialog = false; });
        ConfirmAddLoginCommand = new AsyncRelayCommand(ConfirmAddLoginAsync);

        DeleteLoginCommand = new AsyncRelayCommand<LoginRowViewModel>(async (login, ct) => {
            if (login != null)
            {
                await _vaultService.HardDeleteAsync(login.Id, ct);
                if (WebsiteId != null) await LoadAsync(WebsiteId);
            }
        });
    }

    public async Task LoadAsync(string websiteId)
    {
        WebsiteId = websiteId;
        var w = await _vaultService.GetWebsiteAsync(websiteId);
        if (w != null)
        {
            Name = w.Name;
            PrimaryUrl = w.PrimaryUrl ?? string.Empty;
            Notes = w.Notes ?? string.Empty;
            Tags = string.Join(", ", w.Tags ?? Array.Empty<string>());
            IsFavorite = w.IsFavorite;

            Logins.Clear();
            var logins = await _vaultService.ListWebsiteLoginsAsync(websiteId);
            foreach (var l in logins)
            {
                Logins.Add(new LoginRowViewModel(l, _clipboard, _vaultService));
            }
        }
    }

    private async Task ConfirmAddLoginAsync()
    {
        if (_vaultService == null) return;
        if (string.IsNullOrWhiteSpace(WebsiteId))
        {
            // Auto save website first if newly creating
            if (string.IsNullOrWhiteSpace(Name)) Name = "موقع جديد";
            var now = DateTimeOffset.UtcNow;
            WebsiteId = Guid.NewGuid().ToString("N");
            var w = new Website(
                WebsiteId, Name, PrimaryUrl, Array.Empty<string>(), Notes,
                Array.Empty<string>(), IsFavorite, now, now, null);
            await _vaultService.SaveWebsiteAsync(w);
        }

        var loginNow = DateTimeOffset.UtcNow;
        var login = new WebsiteLogin(
            Guid.NewGuid().ToString("N"),
            WebsiteId,
            string.IsNullOrWhiteSpace(NewLoginLabel) ? "حساب رئيسي" : NewLoginLabel,
            NewEmail,
            NewUsername,
            NewPassword,
            string.Empty,
            NewTotpSecret?.Trim() ?? string.Empty,
            Array.Empty<string>(),
            string.Empty,
            false,
            loginNow,
            loginNow);

        await _vaultService.SaveWebsiteLoginAsync(login);
        ShowAddLoginDialog = false;
        NewEmail = string.Empty;
        NewUsername = string.Empty;
        NewPassword = string.Empty;
        NewTotpSecret = string.Empty;
        await LoadAsync(WebsiteId);
    }

    private async Task SaveAsync()
    {
        if (_vaultService == null) return;
        if (string.IsNullOrWhiteSpace(Name)) return;
        var now = DateTimeOffset.UtcNow;
        var tags = Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var w = new Website(
            WebsiteId ?? Guid.NewGuid().ToString("N"),
            Name, PrimaryUrl, Array.Empty<string>(), Notes,
            tags, IsFavorite, now, now, null);
        await _vaultService.SaveWebsiteAsync(w);
        _navigateBack?.Invoke();
    }

    private async Task TrashAsync()
    {
        if (WebsiteId != null)
        {
            await _vaultService.SoftDeleteAsync(WebsiteId);
            _navigateBack();
        }
    }

    private async Task RestoreAsync()
    {
        if (WebsiteId != null)
        {
            await _vaultService.RestoreFromTrashAsync(WebsiteId);
        }
    }

    private async Task ToggleFavoriteAsync()
    {
        if (WebsiteId != null)
        {
            IsFavorite = !IsFavorite;
            await _vaultService.SetFavoriteAsync(WebsiteId, IsFavorite);
        }
    }

    public override void ClearSensitiveData()
    {
        NewPassword = string.Empty;
        NewTotpSecret = string.Empty;
        foreach (var login in Logins) login.ClearSensitiveData();
    }
}
