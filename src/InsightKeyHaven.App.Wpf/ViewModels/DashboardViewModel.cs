using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class DashboardViewModel : ViewModelBase
{
    private readonly VaultService _vaultService;
    private readonly Action _lockAction;
    private readonly RecentItemsService _recentItemsService;
    private readonly Action<string> _navigateCallback;

    private DashboardSummary? _summary;
    public DashboardSummary? Summary
    {
        get => _summary;
        private set => SetProperty(ref _summary, value);
    }

    public string VaultLocation { get; }
    public ObservableCollection<RecentItemViewModel> RecentItems { get; } = new();

    public ICommand LockCommand { get; }
    public ICommand QuickAddCommand { get; }
    public ICommand NavigateCommand { get; }
    public ICommand OpenSearchCommand { get; }
    public ICommand CopyVaultLocationCommand { get; }

    private string _copyStatusMessage = string.Empty;
    public string CopyStatusMessage
    {
        get => _copyStatusMessage;
        set => SetProperty(ref _copyStatusMessage, value);
    }

    // Parameterless constructor for screenshot rendering mode
    public DashboardViewModel()
    {
        LockCommand = new RelayCommand(() => { });
        QuickAddCommand = new RelayCommand(() => { });
        NavigateCommand = new RelayCommand<string>(_ => { });
        OpenSearchCommand = new RelayCommand(() => { });
        CopyVaultLocationCommand = new RelayCommand(() => { });
        _lockAction = () => { };
        _navigateCallback = _ => { };
        VaultLocation = "Demo vault location";
        _recentItemsService = null!;
        _vaultService = null!;
        _summary = new DashboardSummary(576, 639, 10744, 3910, 0, 0, 0, 12, 0);
    }

    public DashboardViewModel(VaultService vaultService, Action lockAction, string vaultLocation, RecentItemsService recentItems, Action<string> navigateCallback)
    {
        _vaultService = vaultService;
        _lockAction = lockAction;
        VaultLocation = vaultLocation;
        _recentItemsService = recentItems;
        _navigateCallback = navigateCallback;

        LockCommand = new RelayCommand(_lockAction);
        QuickAddCommand = new RelayCommand(() => _navigateCallback("QuickAdd"));
        NavigateCommand = new RelayCommand<string>(section => _navigateCallback(section));
        OpenSearchCommand = new RelayCommand(() => _navigateCallback("Search"));
        CopyVaultLocationCommand = new RelayCommand(() =>
        {
            if (!string.IsNullOrEmpty(VaultLocation))
            {
                try
                {
                    System.Windows.Clipboard.SetText(VaultLocation);
                    CopyStatusMessage = "تم النسخ بنجاح!";
                }
                catch { }
            }
        });
    }

    public async Task LoadAsync()
    {
        try
        {
            Summary = await _vaultService.GetDashboardSummaryAsync();
            RecentItems.Clear();
            foreach (var item in _recentItemsService.GetRecent())
            {
                RecentItems.Add(new RecentItemViewModel(item));
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error loading dashboard: {ex}");
        }
    }
}
