using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.App.Wpf.ViewModels;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Security.Vault;
using InsightKeyHaven.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public sealed class SessionBrowserSecurityTests : IDisposable
{
    private string _root = null!;
    private VaultSession _session = null!;
    private VaultCoordinator _coordinator = null!;
    private VaultService _vault = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        _root = Path.Combine(Path.GetTempPath(), "KeyHavenSessionTests", Guid.NewGuid().ToString("N"));
        var paths = new AppPaths(_root);
        paths.EnsureDirectories();
        var db = new VaultDatabaseInitializer(paths.DatabasePath);
        await db.InitializeAsync();
        var cipher = new AesGcmCipher();
        _session = new VaultSession();
        _session.Unlock(RandomNumberGenerator.GetBytes(32));
        var bootstrap = new VaultBootstrapService(new Argon2idKeyDeriver(), cipher, new JsonVaultMetadataStore(paths.MetadataPath), _session);
        _coordinator = new VaultCoordinator(paths, bootstrap, db, _session);
        _vault = new VaultService(_coordinator, new VaultRepository(db, new EncryptedItemRepository(paths.DatabasePath, cipher)), paths);
        var now = DateTimeOffset.UtcNow;
        await _vault.SaveWebsiteAsync(new Website("site", "example.com.attacker.test", "https://example.com/account", [], "", [], false, now, now, null));
        await _vault.SaveWebsiteLoginAsync(new WebsiteLogin("login", "site", "Test", "synthetic", "", "synthetic-test-value", "", "", [], "", false, now, now));
    }

    public void Dispose() { _coordinator?.Dispose(); _session?.Dispose(); }
    [TestCleanup]
    public void Cleanup()
    {
        _session.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_root, true);
    }

    [TestMethod]
    [DataRow("https://example.com.attacker.tld", 0)]
    [DataRow("https://notexample.com", 0)]
    [DataRow("https://sub.example.com", 0)]
    [DataRow("https://www.example.com", 0)]
    [DataRow("https://example.com.attacker.test", 0)]
    [DataRow("https://EXAMPLE.com./path", 1)]
    [DataRow("https://example.com/path", 1)]
    [DataRow("https://example.com@attacker.test", 0)]
    [DataRow("file://example.com/path", 0)]
    public async Task BrowserCredentialsRequireExactCanonicalHttpHost(string url, int expectedCount)
    {
        using var server = new VaultIpcServer(_coordinator, _vault);
        using var response = await Request(server, JsonSerializer.Serialize(new { type = "get_logins_for_url", url }));
        Assert.AreEqual(expectedCount, response.RootElement.GetProperty("logins").GetArrayLength());
    }

    [TestMethod]
    public async Task LockingLauncherClearsResultsSelectionAndDisablesCopy()
    {
        var dismissed = false;
        var launcher = new QuickLauncherViewModel(_vault, new ClipboardService(), () => dismissed = true, () => { });
        await launcher.SearchAsync("");
        Assert.AreEqual(1, launcher.Results.Count);
        var stale = launcher.SelectedItem;
        launcher.IsVaultLocked = true;
        Assert.AreEqual(0, launcher.Results.Count);
        Assert.IsNull(launcher.SelectedItem);
        Assert.AreEqual(string.Empty, stale!.SecretValue);
        Assert.IsFalse(launcher.CopyAndDismissCommand.CanExecute(stale));
        launcher.SelectedItem = stale;
        Assert.IsNull(launcher.SelectedItem);
        launcher.CopyAndDismissCommand.Execute(stale);
        Assert.IsFalse(launcher.IsFeedbackVisible);
        Assert.IsTrue(dismissed);
    }

    [TestMethod]
    public async Task LockedLauncherSearchCannotRepopulateDecryptedResults()
    {
        var launcher = new QuickLauncherViewModel(_vault, new ClipboardService(), () => { }, () => { });
        launcher.IsVaultLocked = true;
        await launcher.SearchAsync("");
        Assert.AreEqual(0, launcher.Results.Count);
        Assert.IsNull(launcher.SelectedItem);
    }

    [TestMethod]
    public void PersistedClipboardTimeoutIsAppliedByMainWindowViewModel()
    {
        var paths = new AppPaths(_root);
        File.WriteAllText(Path.Combine(paths.ConfigurationDirectory, "settings.json"), "{\"ClipboardClearSeconds\":120}");
        var settings = new UserSettingsService(paths);
        var clipboard = new ClipboardService();
        using var main = new MainWindowViewModel(_coordinator, _vault, new RecentItemsService(), clipboard, settings);
        var property = typeof(ClipboardService).GetProperty("ClearAfterSeconds");
        Assert.IsNotNull(property, "Clipboard timeout must be configurable from persisted preferences.");
        Assert.AreEqual(120, property.GetValue(clipboard));
    }

    [TestMethod]
    public async Task BrowserLockRunsFullMainWindowCleanup()
    {
        using var server = new VaultIpcServer(_coordinator, _vault);
        var constructor = typeof(MainWindowViewModel).GetConstructors().FirstOrDefault(c => c.GetParameters().Any(p => p.ParameterType == typeof(VaultIpcServer)));
        Assert.IsNotNull(constructor, "Desktop must subscribe its full lock path to IPC.");
        var settings = new UserSettingsService(new AppPaths(_root));
        using var main = (MainWindowViewModel)constructor.Invoke([_coordinator, _vault, new RecentItemsService(), new ClipboardService(), settings, null, server]);
        var notified = false;
        main.UnlockedStateChanged += unlocked => notified = !unlocked;
        using var response = await Request(server, "{\"type\":\"lock_vault\"}");
        Assert.AreEqual("ok", response.RootElement.GetProperty("status").GetString());
        Assert.IsFalse(_coordinator.IsUnlocked);
        Assert.IsTrue(notified);
        Assert.IsInstanceOfType<UnlockViewModel>(main.CurrentViewModel);
    }

    [TestMethod]
    public async Task SearchNotifiesCopyCommandAvailabilityAfterPopulatingResults()
    {
        var launcher = new QuickLauncherViewModel(_vault, new ClipboardService(), () => { }, () => { });
        var notifications = 0;
        launcher.CopyAndDismissCommand.CanExecuteChanged += (_, _) => notifications++;
        await launcher.SearchAsync("");
        Assert.IsTrue(launcher.CopyAndDismissCommand.CanExecute(null));
        Assert.IsGreaterThan(0, notifications);
    }

    [TestMethod]
    public void ClipboardTimeoutTracksSavedPreferencesWithoutSystemIntegration()
    {
        var constructor = typeof(UserSettingsService).GetConstructor([typeof(AppPaths), typeof(bool)]);
        Assert.IsNotNull(constructor, "Isolated settings persistence must allow disabling system integration.");
        var settings = (UserSettingsService)constructor.Invoke([new AppPaths(_root), false]);
        var clipboard = new ClipboardService();
        using var main = new MainWindowViewModel(_coordinator, _vault, new RecentItemsService(), clipboard, settings);
        settings.SaveSettings(new UserSettings { ClipboardClearSeconds = 60 });
        Assert.AreEqual(60, typeof(ClipboardService).GetProperty("ClearAfterSeconds")!.GetValue(clipboard));
        Assert.AreEqual(60, settings.LoadSettings().ClipboardClearSeconds);
    }

    [TestMethod]
    public void MainWindowNavigationSharesSecureClipboardWithWebsiteList()
    {
        var clipboard = new ClipboardService();
        using var main = new MainWindowViewModel(_coordinator, _vault, new RecentItemsService(), clipboard, new UserSettingsService(new AppPaths(_root), false));
        main.NavigateToWebsites();
        Assert.IsInstanceOfType<WebsiteListViewModel>(main.CurrentViewModel);
        var field = typeof(WebsiteListViewModel).GetField("_clipboardService", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.AreSame(clipboard, field.GetValue(main.CurrentViewModel));
    }

    [TestMethod]
    public async Task FavoriteOpenCommandNavigatesToSeededWebsiteDetail()
    {
        await _vault.SetFavoriteAsync("site", true);
        using var main = new MainWindowViewModel(_coordinator, _vault, new RecentItemsService(), new ClipboardService(), new UserSettingsService(new AppPaths(_root), false));
        main.NavigateToFavorites();
        Assert.IsInstanceOfType<FavoritesViewModel>(main.CurrentViewModel);
        var favorites = (FavoritesViewModel)main.CurrentViewModel;
        await favorites.LoadAsync();
        var favorite = favorites.Items.Single(f => f.Id == "site");
        favorite.OpenCommand.Execute(null);
        Assert.AreNotSame(favorites, main.CurrentViewModel);
        Assert.IsInstanceOfType<WebsiteDetailViewModel>(main.CurrentViewModel);
        Assert.AreEqual("site", ((WebsiteDetailViewModel)main.CurrentViewModel).WebsiteId);
    }

    private static async Task<JsonDocument> Request(VaultIpcServer server, string json)
    {
        var method = typeof(VaultIpcServer).GetMethod("HandleRequestJsonAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return JsonDocument.Parse(await (Task<string>)method.Invoke(server, [json, CancellationToken.None])!);
    }
}

