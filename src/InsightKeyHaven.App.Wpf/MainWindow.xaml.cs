using System;
using System.Diagnostics.CodeAnalysis;
using System.Windows;
using Microsoft.Win32;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.App.Wpf.ViewModels;
using InsightKeyHaven.App.Wpf.Views;

namespace InsightKeyHaven.App.Wpf;

[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "WPF Window owns services for its UI lifetime and disposes them from the Closed event.")]
public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly InactivityMonitor _inactivityMonitor;
    private readonly TrayService _trayService;
    private readonly GlobalHotkeyService _hotkeyService;
    private QuickLauncherWindow? _quickLauncherWindow;

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        _inactivityMonitor = new InactivityMonitor(TimeSpan.FromMinutes(Math.Clamp(_viewModel.UserSettings.Current.AutoLockMinutes, 1, 1440)), OnInactivityTimeout);
        _trayService = new TrayService();
        _hotkeyService = new GlobalHotkeyService();

        Loaded += OnLoaded;
        Closed += OnClosed;
        _viewModel.UnlockedStateChanged += OnUnlockedStateChanged;
        _viewModel.UserSettings.SettingsChanged += OnSettingsChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await _viewModel.InitializeAsync();
        OnUnlockedStateChanged(_viewModel.IsUnlocked);

        _trayService.Initialize(this);
        _trayService.OpenMainWindowRequested += RestoreMainWindow;
        _trayService.OpenQuickSearchRequested += ShowQuickLauncher;
        _trayService.LockVaultRequested += () => _viewModel.LockVault();
        _trayService.ExitAppRequested += () => Application.Current.Shutdown();

        _hotkeyService.Register(this);
        _hotkeyService.HotkeyPressed += ShowQuickLauncher;
    }

    public void ShowQuickLauncher()
    {
        var foregroundWindow = DesktopAutoTypeService.CaptureForegroundWindow();

        if (_quickLauncherWindow == null)
        {
            var vm = new QuickLauncherViewModel(
                _viewModel.VaultService,
                _viewModel.Clipboard,
                () => _quickLauncherWindow?.Hide(),
                RestoreMainWindow
            );
            _quickLauncherWindow = new QuickLauncherWindow { DataContext = vm };
        }

        ((QuickLauncherViewModel)_quickLauncherWindow.DataContext).IsVaultLocked = !_viewModel.IsUnlocked;
        _ = ((QuickLauncherViewModel)_quickLauncherWindow.DataContext).RefreshStateAsync(foregroundWindow);
        _quickLauncherWindow.ShowLauncher();
    }

    public void RestoreMainWindow()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
    }

    private void OnUnlockedStateChanged(bool isUnlocked)
    {
        if (isUnlocked && _viewModel.UserSettings.Current.AutoLockMinutes > 0)
        {
            _inactivityMonitor.Start();
        }
        else
        {
            _inactivityMonitor.Stop();
        }
        if (!isUnlocked && _quickLauncherWindow?.DataContext is QuickLauncherViewModel launcher)
        {
            launcher.IsVaultLocked = true;
            _quickLauncherWindow.Hide();
        }
    }

    private void OnSettingsChanged(UserSettings settings)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => OnSettingsChanged(settings));
            return;
        }
        _inactivityMonitor.UpdateTimeout(TimeSpan.FromMinutes(Math.Clamp(settings.AutoLockMinutes, 1, 1440)));
        OnUnlockedStateChanged(_viewModel.IsUnlocked);
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason != SessionSwitchReason.SessionLock) return;
        Dispatcher.Invoke(() =>
        {
            if (_viewModel.UserSettings.Current.LockOnWindowsLock && _viewModel.IsUnlocked)
                _viewModel.LockVault();
        });
    }

    private void OnInactivityTimeout()
    {
        _viewModel.LockVault();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        _viewModel.UserSettings.SettingsChanged -= OnSettingsChanged;
        _viewModel.UnlockedStateChanged -= OnUnlockedStateChanged;
        _hotkeyService.Dispose();
        _trayService.Dispose();
        _quickLauncherWindow?.Close();
        _inactivityMonitor.Dispose();
        _viewModel.Dispose();
    }
}
