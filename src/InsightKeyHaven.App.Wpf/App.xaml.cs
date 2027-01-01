using System.Windows;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.App.Wpf.ViewModels;
using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Security.Vault;
using InsightKeyHaven.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace InsightKeyHaven.App.Wpf;

public partial class App : Application
{
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (sender, args) =>
        {
            System.Diagnostics.Debug.WriteLine($"[CRITICAL] Unhandled UI Exception: {args.Exception}");
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
        {
            System.Diagnostics.Debug.WriteLine($"[CRITICAL] Fatal Domain Exception: {args.ExceptionObject}");
        };

        base.OnStartup(e);

        if (e.Args.Length > 0 && (e.Args[0].StartsWith("chrome-extension://", StringComparison.OrdinalIgnoreCase) ||
                                  e.Args[0].StartsWith("edge-extension://", StringComparison.OrdinalIgnoreCase) ||
                                  e.Args[0] == "--native-messaging-host"))
        {
            try
            {
                NativeMessagingHostRunner.RunAsync().GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CRITICAL] Native Messaging Host exception: {ex}");
            }
            finally
            {
                Environment.Exit(0);
            }
            return;
        }

        if (e.Args.Length > 0 && e.Args[0] == "--capture-screenshots")
        {
            try
            {
                var outDir = e.Args.Length > 1 ? e.Args[1] : "docs/screenshots";
                System.IO.Directory.CreateDirectory(outDir);
                RenderScreenshots(outDir);
            }
            catch (Exception ex)
            {
                System.IO.File.WriteAllText("screenshot_error.log", ex.ToString());
            }
            finally
            {
                Environment.Exit(0);
            }
            return;
        }

        var serviceCollection = new ServiceCollection();
        ConfigureServices(serviceCollection);
        _services = serviceCollection.BuildServiceProvider(validateScopes: true);

        // Start background IPC server for Browser Extension
        _services.GetRequiredService<VaultIpcServer>().Start();

        var userSettings = _services.GetRequiredService<UserSettingsService>();
        LocalizationService.ApplyLanguage(userSettings.Current.Language);
        ThemeService.ApplyTheme(userSettings.Current.Theme);

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
    }

    private static void RenderScreenshots(string outDir)
    {
        var dashboardView = new Views.DashboardView();
        dashboardView.DataContext = new ViewModels.DashboardViewModel();
        SaveVisual(dashboardView, 1366, 768, 96, System.IO.Path.Combine(outDir, "dashboard_1366x768_100.png"));
        SaveVisual(dashboardView, 1366, 768, 120, System.IO.Path.Combine(outDir, "dashboard_1366x768_125.png"));
        SaveVisual(dashboardView, 1366, 768, 144, System.IO.Path.Combine(outDir, "dashboard_1366x768_150.png"));
        SaveVisual(dashboardView, 1600, 900, 96, System.IO.Path.Combine(outDir, "dashboard_1600x900_100.png"));

        var createView = new Views.CreateVaultView();
        createView.DataContext = new ViewModels.CreateVaultViewModel((p, ct) => System.Threading.Tasks.Task.CompletedTask);
        SaveVisual(createView, 1280, 720, 96, System.IO.Path.Combine(outDir, "create_vault_100.png"));

        var unlockView = new Views.UnlockView();
        unlockView.DataContext = new ViewModels.UnlockViewModel((p, ct) => System.Threading.Tasks.Task.FromResult(true));
        SaveVisual(unlockView, 1280, 720, 96, System.IO.Path.Combine(outDir, "unlock_100.png"));

        SaveVisual(new Views.WebsitesView { DataContext = new ViewModels.WebsiteListViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "websites_100.png"));
        SaveVisual(new Views.AppsView { DataContext = new ViewModels.AppListViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "apps_100.png"));
        SaveVisual(new Views.LicensesView { DataContext = new ViewModels.LicenseListViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "licenses_100.png"));
        SaveVisual(new Views.SecureNotesView { DataContext = new ViewModels.SecureNoteListViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "securenotes_100.png"));
        SaveVisual(new Views.FavoritesView { DataContext = new ViewModels.FavoritesViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "favorites_100.png"));
        SaveVisual(new Views.TrashView { DataContext = new ViewModels.TrashViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "trash_100.png"));
        SaveVisual(new Views.SearchView { DataContext = new ViewModels.SearchViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "search_100.png"));
        SaveVisual(new Views.QuickAddView { DataContext = new ViewModels.QuickAddViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "quickadd_100.png"));
        SaveVisual(new Views.AppDetailView { DataContext = new ViewModels.AppDetailViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "appdetail_100.png"));
        SaveVisual(new Views.SecurityCenterView { DataContext = new ViewModels.SecurityCenterViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "securitycenter_100.png"));
        SaveVisual(new Views.SecurityCenterView { DataContext = new ViewModels.SecurityCenterViewModel() }, 1366, 768, 144, System.IO.Path.Combine(outDir, "securitycenter_150.png"));
        SaveVisual(new Views.PasswordGeneratorView { DataContext = new ViewModels.PasswordGeneratorViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "passwordgenerator_100.png"));
        SaveVisual(new Views.BackupCenterView { DataContext = new ViewModels.BackupCenterViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "backupcenter_100.png"));
        SaveVisual(new Views.ImportCenterView { DataContext = new ViewModels.ImportCenterViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "importcenter_100.png"));
        SaveVisual(new Views.DocumentsView { DataContext = new ViewModels.DocumentsViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "documents_100.png"));
        SaveVisual(new Views.VaultCleanupView { DataContext = new ViewModels.VaultCleanupViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "vaultcleanup_100.png"));
        SaveVisual(new Views.WebsiteDetailView { DataContext = new ViewModels.WebsiteDetailViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "websitedetail_100.png"));
        SaveVisual(new Views.SecureNoteDetailView { DataContext = new ViewModels.SecureNoteDetailViewModel() }, 1366, 768, 96, System.IO.Path.Combine(outDir, "securenottedetail_100.png"));
        SaveVisual(new Views.SettingsView { DataContext = new ViewModels.SettingsViewModel { SelectedTabIndex = 0 } }, 1366, 768, 96, System.IO.Path.Combine(outDir, "settings_100.png"));
        SaveVisual(new Views.SettingsView { DataContext = new ViewModels.SettingsViewModel { SelectedTabIndex = 1 } }, 1366, 768, 96, System.IO.Path.Combine(outDir, "settings_system_100.png"));
        SaveVisual(new Views.SettingsView { DataContext = new ViewModels.SettingsViewModel { SelectedTabIndex = 4 } }, 1366, 768, 96, System.IO.Path.Combine(outDir, "settings_about_100.png"));
    }

    private static void SaveVisual(FrameworkElement element, int width, int height, double dpi, string outputPath)
    {
        element.Width = width;
        element.Height = height;
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();

        double scale = dpi / 96.0;
        int pixelWidth = (int)(width * scale);
        int pixelHeight = (int)(height * scale);

        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(pixelWidth, pixelHeight, dpi, dpi, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(element);

        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var stream = System.IO.File.Create(outputPath);
        encoder.Save(stream);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<AppPaths>();
        services.AddSingleton<LicenseManagerService>();
        services.AddSingleton<AesGcmCipher>();
        services.AddSingleton<Argon2idKeyDeriver>();
        services.AddSingleton<VaultSession>();
        services.AddSingleton(sp => new JsonVaultMetadataStore(sp.GetRequiredService<AppPaths>().MetadataPath));
        services.AddSingleton<VaultBootstrapService>();
        services.AddSingleton(sp => new VaultDatabaseInitializer(sp.GetRequiredService<AppPaths>().DatabasePath));
        services.AddSingleton<VaultCoordinator>();
        
        // Agent 2 new services
        services.AddSingleton(sp => new EncryptedItemRepository(
            sp.GetRequiredService<AppPaths>().DatabasePath,
            sp.GetRequiredService<AesGcmCipher>()));
        services.AddSingleton<VaultRepository>();
        services.AddSingleton<VaultService>();
        services.AddSingleton<ClipboardService>();
        services.AddSingleton<SearchService>();
        services.AddSingleton<RecentItemsService>();
        services.AddSingleton<UserSettingsService>();
        services.AddSingleton<InsightKeyHaven.Security.Cryptography.VaultBackupService>();
        services.AddSingleton<InsightKeyHaven.Security.PasswordHealth.PasswordHealthAnalyzer>();
        services.AddSingleton<InsightKeyHaven.Security.PasswordHealth.SecurityEventManager>();
        services.AddSingleton<BrowserExtensionService>();
        services.AddSingleton<VaultIpcServer>();
        services.AddSingleton<LocalIconService>();

        // ViewModels
        services.AddTransient<WebsiteListViewModel>();
        services.AddTransient<WebsiteDetailViewModel>();
        services.AddTransient<AppListViewModel>();
        services.AddTransient<LicenseListViewModel>();
        services.AddTransient<AppDetailViewModel>();
        services.AddTransient<SecureNoteListViewModel>();
        services.AddTransient<SecureNoteDetailViewModel>();
        services.AddTransient<FavoritesViewModel>();
        services.AddTransient<TrashViewModel>();
        services.AddTransient<SearchViewModel>();
        services.AddTransient<QuickAddViewModel>();
        services.AddTransient<SecurityCenterViewModel>();
        services.AddTransient<PasswordGeneratorViewModel>();
        services.AddTransient<BackupCenterViewModel>();
        services.AddTransient<VaultCleanupViewModel>();
        services.AddTransient<SettingsViewModel>();

        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();
    }
}
