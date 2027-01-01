using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class WebsiteListViewModel : ViewModelBase
{
    private readonly VaultService _vaultService;
    private readonly Action<string?> _navigateToDetail;
    private readonly List<WebsiteRowViewModel> _allWebsites = new();

    public ObservableRangeCollection<WebsiteRowViewModel> Items { get; } = new();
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

    private WebsiteRowViewModel? _selectedItem;
    public WebsiteRowViewModel? SelectedItem
    {
        get => _selectedItem;
        set => SetProperty(ref _selectedItem, value);
    }

    public ICommand AddCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand ClearSearchCommand { get; }
    public ICommand SelectTagCommand { get; }
    public ICommand CopyCommand { get; }

    private readonly ClipboardService? _clipboardService;

    // Parameterless constructor for screenshot rendering
    public WebsiteListViewModel()
    {
        _vaultService = null!; _navigateToDetail = _ => { };
        AddCommand = new RelayCommand(() => { }); EditCommand = new RelayCommand<WebsiteRowViewModel>(_ => { });
        DeleteCommand = new RelayCommand<WebsiteRowViewModel>(_ => { });
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
        SelectTagCommand = new RelayCommand<string>(t => SelectedTag = t ?? AllTagLabel);
        CopyCommand = new RelayCommand<string>(_ => { });
    }

    public WebsiteListViewModel(VaultService vaultService, Action<string?> navigateToDetail, ClipboardService? clipboardService = null)
    {
        _vaultService = vaultService;
        _navigateToDetail = navigateToDetail;
        _clipboardService = clipboardService;

        AddCommand = new RelayCommand(() => _navigateToDetail(null));
        EditCommand = new RelayCommand<WebsiteRowViewModel>(item => {
            if (item != null) _navigateToDetail(item.Id);
        });
        DeleteCommand = new AsyncRelayCommand<WebsiteRowViewModel>(async (item, ct) => {
            if (item != null)
            {
                await _vaultService.SoftDeleteAsync(item.Id, ct);
                await LoadAsync();
            }
        });
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
        SelectTagCommand = new RelayCommand<string>(t => SelectedTag = t ?? AllTagLabel);
        CopyCommand = new RelayCommand<string>(val =>
        {
            if (!string.IsNullOrEmpty(val))
            {
                if (_clipboardService != null)
                    _clipboardService.CopySecure(val);
                else
                    System.Windows.Clipboard.SetText(val);
            }
        });
    }

    public async Task LoadAsync()
    {
        _allWebsites.Clear();
        var websites = await _vaultService.ListWebsitesAsync(false);
        var loginCounts = await _vaultService.GetChildCountsByParentAsync("website_login");
        var allLogins = await _vaultService.ListAllWebsiteLoginsAsync();
        var loginsByWebId = allLogins.GroupBy(l => l.WebsiteId).ToDictionary(g => g.Key, g => g.ToList());

        foreach (var w in websites)
        {
            var count = loginCounts.TryGetValue(w.Id, out var c) ? c : 0;
            loginsByWebId.TryGetValue(w.Id, out var webLogins);
            _allWebsites.Add(new WebsiteRowViewModel(w, count, webLogins));
        }

        UpdateAvailableTags();
        ApplyFilter();
    }

    private void UpdateAvailableTags()
    {
        AvailableTags.Clear();
        AvailableTags.Add(AllTagLabel);

        var tags = _allWebsites
            .Where(w => w.Tags != null)
            .SelectMany(w => w.Tags)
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
        var query = _searchText?.Trim() ?? string.Empty;
        var tagFilter = SelectedTag;

        var filtered = _allWebsites.AsEnumerable();

        if (!string.IsNullOrEmpty(tagFilter) && tagFilter != AllTagLabel)
        {
            filtered = filtered.Where(w =>
                w.Tags != null && w.Tags.Any(t => string.Equals(t, tagFilter, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrEmpty(query))
        {
            filtered = filtered.Where(w =>
                (w.DisplayName != null && w.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                (w.Description != null && w.Description.Contains(query, StringComparison.OrdinalIgnoreCase)));
        }

        Items.ReplaceRange(filtered);
        OnPropertyChanged(nameof(HasItems));
    }
}
