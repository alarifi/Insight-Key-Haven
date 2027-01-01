using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;

namespace InsightKeyHaven.App.Wpf.ViewModels;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "CTS lifecycle managed within search operations")]
public class SearchViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;
    private readonly Action<string, string>? _onNavigateToItem;

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                OnPropertyChanged(nameof(HasSearchText));
                _ = PerformSearchAsync();
            }
        }
    }

    public bool HasSearchText => !string.IsNullOrWhiteSpace(_searchText);

    private bool _isSearching;
    public bool IsSearching { get => _isSearching; set => SetProperty(ref _isSearching, value); }

    public ObservableRangeCollection<SearchResultViewModel> Results { get; } = new();
    public ObservableRangeCollection<SearchResultViewModel> Items => Results;

    public bool HasResults => Results.Count > 0;
    public bool HasNoResults => !IsSearching && !string.IsNullOrWhiteSpace(SearchText) && Results.Count == 0;
    public bool IsEmptyQuery => string.IsNullOrWhiteSpace(SearchText);

    public ICommand SearchCommand { get; }
    public ICommand ClearSearchCommand { get; }

    private CancellationTokenSource? _searchCts;

    public SearchViewModel()
    {
        SearchCommand = new RelayCommand(() => { });
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
    }

    public SearchViewModel(VaultService vaultService, Action<string, string>? onNavigateToItem = null)
    {
        _vaultService = vaultService;
        _onNavigateToItem = onNavigateToItem;
        SearchCommand = new AsyncRelayCommand(PerformSearchAsync);
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
    }

    public async Task PerformSearchAsync()
    {
        if (_vaultService == null || string.IsNullOrWhiteSpace(SearchText))
        {
            Results.Clear();
            OnPropertyChanged(nameof(HasResults));
            OnPropertyChanged(nameof(HasNoResults));
            OnPropertyChanged(nameof(IsEmptyQuery));
            return;
        }
        _searchCts?.Cancel();
        _searchCts = new CancellationTokenSource();
        var ct = _searchCts.Token;
        try
        {
            IsSearching = true;
            OnPropertyChanged(nameof(HasNoResults));
            await Task.Delay(150, ct); // snappy debounce
            var results = await _vaultService.SearchByNameAsync(SearchText, ct);
            if (!ct.IsCancellationRequested)
            {
                var list = new List<SearchResultViewModel>();
                foreach (var r in results)
                {
                    list.Add(new SearchResultViewModel(r.Id, r.ItemType, r.DisplayName, () => _onNavigateToItem?.Invoke(r.Id, r.ItemType)));
                }
                Results.ReplaceRange(list);
                OnPropertyChanged(nameof(HasResults));
                OnPropertyChanged(nameof(HasNoResults));
                OnPropertyChanged(nameof(IsEmptyQuery));
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Search error: {ex}"); }
        finally
        {
            IsSearching = false;
            OnPropertyChanged(nameof(HasNoResults));
        }
    }
}

public class SearchResultViewModel : ViewModelBase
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
        "license_entry" => "ترخيص ورمز تفعيل",
        "document" => "مستند مشفر",
        _ => ItemType
    };

    public string IconPath => ItemType switch
    {
        "website" => "/Assets/Icons/02_globe.png",
        "application" => "/Assets/Icons/03_apps_grid.png",
        "secure_note" => "/Assets/Icons/05_document_blue.png",
        "website_login" => "/Assets/Icons/08_key.png",
        "license_entry" => "/Assets/Icons/07_verified_shield.png",
        "document" => "/Assets/Icons/04_document_gold.png",
        _ => "/Assets/Icons/19_search.png"
    };

    public ICommand OpenCommand { get; }
    public ICommand EditCommand => OpenCommand;

    public SearchResultViewModel(string id, string itemType, string displayName, Action? onOpen = null)
    {
        Id = id;
        ItemType = itemType;
        DisplayName = displayName;
        OpenCommand = new RelayCommand(() => onOpen?.Invoke());
    }
}
