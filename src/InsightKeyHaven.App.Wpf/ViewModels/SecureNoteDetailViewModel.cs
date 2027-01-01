using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class SecureNoteDetailViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;
    private readonly ClipboardService? _clipboard;
    private readonly Action? _navigateBack;

    public string? NoteId { get; private set; }

    private string _title = string.Empty;
    public string Title { get => _title; set => SetProperty(ref _title, value); }

    private string _secretType = string.Empty;
    public string SecretType { get => _secretType; set => SetProperty(ref _secretType, value); }

    private string _environment = string.Empty;
    public string Environment { get => _environment; set => SetProperty(ref _environment, value); }

    private string _notes = string.Empty;
    public string Notes { get => _notes; set => SetProperty(ref _notes, value); }

    private string _tags = string.Empty;
    public string Tags { get => _tags; set => SetProperty(ref _tags, value); }

    private bool _isFavorite;
    public bool IsFavorite { get => _isFavorite; set => SetProperty(ref _isFavorite, value); }

    private bool _isSecretRevealed;
    public bool IsSecretRevealed { get => _isSecretRevealed; set => SetProperty(ref _isSecretRevealed, value); }

    private string _secretPlain = string.Empty;
    public string SecretPlain
    {
        get => _secretPlain;
        set => SetProperty(ref _secretPlain, value);
    }

    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand TrashCommand { get; }
    public ICommand RestoreCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand RevealSecretCommand { get; }
    public ICommand HideSecretCommand { get; }
    public ICommand CopySecretCommand { get; }

    public SecureNoteDetailViewModel()
    {
        SaveCommand = new RelayCommand(() => { }); TrashCommand = new RelayCommand(() => { });
        CancelCommand = new RelayCommand(() => { });
        RestoreCommand = new RelayCommand(() => { }); ToggleFavoriteCommand = new RelayCommand(() => { });
        RevealSecretCommand = new RelayCommand(() => { }); HideSecretCommand = new RelayCommand(() => { });
        CopySecretCommand = new RelayCommand(() => { });
    }

    public SecureNoteDetailViewModel(VaultService vaultService, ClipboardService clipboard, Action navigateBack)
    {
        _vaultService = vaultService;
        _clipboard = clipboard;
        _navigateBack = navigateBack;

        SaveCommand = new AsyncRelayCommand(SaveAsync);
        CancelCommand = new RelayCommand(() => _navigateBack?.Invoke());
        TrashCommand = new AsyncRelayCommand(TrashAsync);
        RestoreCommand = new AsyncRelayCommand(RestoreAsync);
        ToggleFavoriteCommand = new AsyncRelayCommand(ToggleFavoriteAsync);
        RevealSecretCommand = new RelayCommand(() => IsSecretRevealed = true);
        HideSecretCommand = new RelayCommand(() => { IsSecretRevealed = false; });
        CopySecretCommand = new RelayCommand(() =>
        {
            if (!string.IsNullOrEmpty(SecretPlain)) _clipboard?.CopySecure(SecretPlain);
        });
    }

    public async Task LoadAsync(string noteId)
    {
        if (_vaultService == null) return;
        if (string.IsNullOrWhiteSpace(noteId)) return;
        NoteId = noteId;
        var n = await _vaultService.GetSecureNoteAsync(noteId);
        if (n != null)
        {
            Title = n.Title;
            SecretType = n.SecretType;
            SecretPlain = n.SecretValue;
            Environment = n.Environment;
            Notes = n.Notes;
            Tags = string.Join(", ", n.Tags ?? Array.Empty<string>());
            IsFavorite = n.IsFavorite;
        }
    }

    private async Task SaveAsync()
    {
        if (_vaultService == null) return;
        if (string.IsNullOrWhiteSpace(Title)) return;
        var note = new SecureNote(
            NoteId ?? Guid.NewGuid().ToString("N"),
            Title, SecretType, SecretPlain, Environment, Notes,
            Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            IsFavorite, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _vaultService.SaveSecureNoteAsync(note);
        _navigateBack?.Invoke();
    }

    private async Task TrashAsync()
    {
        if (_vaultService != null && NoteId != null) { await _vaultService.SoftDeleteAsync(NoteId); _navigateBack?.Invoke(); }
    }

    private async Task RestoreAsync()
    {
        if (_vaultService != null && NoteId != null) await _vaultService.RestoreFromTrashAsync(NoteId);
    }

    private async Task ToggleFavoriteAsync()
    {
        if (_vaultService != null && NoteId != null)
        {
            IsFavorite = !IsFavorite;
            await _vaultService.SetFavoriteAsync(NoteId, IsFavorite);
        }
    }

    public override void ClearSensitiveData()
    {
        SecretPlain = string.Empty;
        IsSecretRevealed = false;
    }
}
