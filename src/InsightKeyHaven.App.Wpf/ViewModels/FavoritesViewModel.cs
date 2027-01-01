using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class FavoritesViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;

    public ObservableRangeCollection<FavoriteItemViewModel> Items { get; } = new();
    public bool HasItems => Items.Count > 0;

    public ICommand OpenItemCommand { get; }

    public FavoritesViewModel() { OpenItemCommand = new RelayCommand<FavoriteItemViewModel>(_ => { }); }

    public FavoritesViewModel(VaultService vaultService, Action<string, string> openItem)
    {
        _vaultService = vaultService;
        OpenItemCommand = new RelayCommand<FavoriteItemViewModel>(r =>
        {
            if (r != null) openItem(r.Id, r.ItemType);
        });
    }

    public async Task LoadAsync()
    {
        if (_vaultService == null) return;
        try
        {
            var favorites = await Task.Run(() => _vaultService.ListFavoritesAsync());
            var list = new List<FavoriteItemViewModel>(favorites.Count);
            foreach (var f in favorites)
                list.Add(new FavoriteItemViewModel(f.Id, f.ItemType, f.DisplayName, OpenItemCommand));
            Items.ReplaceRange(list);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Error loading favorites: {ex}"); }
        OnPropertyChanged(nameof(HasItems));
    }
}

public class FavoriteItemViewModel : ViewModelBase
{
    public string Id { get; }
    public string ItemType { get; }
    public string DisplayName { get; }
    public string Description => ItemTypeLabel;
    public string ItemTypeLabel => ItemType switch
    {
        "website" => "موقع",
        "application" => "تطبيق",
        "secure_note" => "ملاحظة آمنة",
        "website_login" => "بيانات دخول",
        _ => ItemType
    };

    public ICommand OpenCommand { get; }

    public FavoriteItemViewModel(string id, string itemType, string displayName, ICommand? openCommand = null)
    {
        Id = id;
        ItemType = itemType;
        DisplayName = displayName;
        OpenCommand = new RelayCommand(() => openCommand?.Execute(this));
    }
}
