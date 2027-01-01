using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class SecureNoteListViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;
    private readonly Action<string?>? _navigateToDetail;

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
                ApplyFilter();
        }
    }

    public ObservableRangeCollection<SecureNoteRowViewModel> Items { get; } = new();
    public bool HasItems => Items.Count > 0;

    public ICommand AddCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand TrashCommand { get; }

    private readonly List<SecureNote> _allNotes = new();

    public SecureNoteListViewModel()
    {
        AddCommand = new RelayCommand(() => { });
        EditCommand = new RelayCommand<SecureNoteRowViewModel>(_ => { });
        TrashCommand = new RelayCommand<SecureNoteRowViewModel>(_ => { });
    }

    public SecureNoteListViewModel(VaultService vaultService, Action<string?> navigateToDetail)
    {
        _vaultService = vaultService;
        _navigateToDetail = navigateToDetail;
        AddCommand = new RelayCommand(() => _navigateToDetail(null));
        EditCommand = new RelayCommand<SecureNoteRowViewModel>(r => _navigateToDetail(r?.Id));
        TrashCommand = new AsyncRelayCommand<SecureNoteRowViewModel>(async (r, ct) =>
        {
            if (r != null) { await _vaultService.SoftDeleteAsync(r.Id, ct); await LoadAsync(); }
        });
    }

    public async Task LoadAsync()
    {
        if (_vaultService == null) return;
        try
        {
            _allNotes.Clear();
            var notes = await _vaultService.ListSecureNotesAsync(false);
            _allNotes.AddRange(notes);
            ApplyFilter();
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Error loading notes: {ex}"); }
        OnPropertyChanged(nameof(HasItems));
    }

    private void ApplyFilter()
    {
        var filter = SearchText.Trim();
        var list = new List<SecureNoteRowViewModel>();
        foreach (var n in _allNotes)
        {
            if (string.IsNullOrEmpty(filter) || n.Title.Contains(filter, StringComparison.OrdinalIgnoreCase))
                list.Add(new SecureNoteRowViewModel(n));
        }
        Items.ReplaceRange(list);
        OnPropertyChanged(nameof(HasItems));
    }
}

public class SecureNoteRowViewModel : ViewModelBase
{
    public string Id { get; }
    public string Title { get; }
    public string SecretType { get; }
    public string Environment { get; }
    public bool IsFavorite { get; }

    public SecureNoteRowViewModel(SecureNote note)
    {
        Id = note.Id;
        Title = note.Title;
        SecretType = note.SecretType;
        Environment = note.Environment;
        IsFavorite = note.IsFavorite;
    }

    public string DisplayName => Title;
    public string Description => !string.IsNullOrEmpty(SecretType) ? (!string.IsNullOrEmpty(Environment) ? $"{SecretType} • {Environment}" : SecretType) : Environment;
}
