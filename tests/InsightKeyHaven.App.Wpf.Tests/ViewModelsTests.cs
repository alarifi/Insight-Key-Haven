using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using InsightKeyHaven.App.Wpf.ViewModels;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.Core.Security;
using InsightKeyHaven.Security.PasswordHealth;
using System.Collections.Generic;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public class ViewModelsTests
{
    [TestMethod]
    public void AppDetailViewModel_ClearSensitiveData_ClearsNothingSinceNoSensitive()
    {
        var vm = new AppDetailViewModel(null!, null!, () => { });
        vm.Name = "Test";
        vm.ClearSensitiveData();
        Assert.AreEqual("Test", vm.Name);
    }

    [TestMethod]
    public void WebsiteDetailViewModel_ClearSensitiveData_ClearsNothing()
    {
        var vm = new WebsiteDetailViewModel(null!, null!, () => { });
        vm.Name = "Test";
        vm.ClearSensitiveData();
        Assert.AreEqual("Test", vm.Name);
    }

    [TestMethod]
    public void SecureNoteDetailViewModel_ClearSensitiveData_ClearsSecretPlain()
    {
        var vm = new SecureNoteDetailViewModel(null!, null!, () => { });
        vm.SecretPlain = "MySecret";
        vm.ClearSensitiveData();
        Assert.AreEqual(string.Empty, vm.SecretPlain);
    }

    [TestMethod]
    public void QuickAddViewModel_ClearSensitiveData_ClearsItemValue()
    {
        var vm = new QuickAddViewModel();
        vm.ItemValue = "SecretPass";
        vm.ClearSensitiveData();
        Assert.AreEqual(string.Empty, vm.ItemValue);
    }
    
    [TestMethod]
    public void QuickAddViewModel_SelectedIndex_UpdatesSelectedType()
    {
        var vm = new QuickAddViewModel();
        vm.SelectedIndex = 2; // Application
        Assert.AreEqual(QuickAddType.Application, vm.SelectedType);
    }

    [TestMethod]
    public void QuickAddViewModel_SelectedType_UpdatesSelectedIndex()
    {
        var vm = new QuickAddViewModel();
        vm.SelectedType = QuickAddType.SecureNote;
        Assert.AreEqual(4, vm.SelectedIndex);
    }

    [TestMethod]
    public void SecurityCenterViewModel_ClearSensitiveData_ClearsProblemItems()
    {
        var analyzer = new PasswordHealthAnalyzer();
        var vm = new SecurityCenterViewModel(null!, analyzer, null!);
        vm.ProblemItems.Add(new SecurityProblemRowViewModel(new PasswordHealthItem("1", Core.VaultItemType.WebsiteLogin, "Title", "Acc", PasswordStrength.Strong, Array.Empty<PasswordHealthIssue>(), 0, 100), null!));
        vm.ClearSensitiveData();
        Assert.AreEqual(0, vm.ProblemItems.Count);
        Assert.IsFalse(vm.HasProblems);
    }

    [TestMethod]
    public void FavoritesViewModel_HasItems_TrueWhenItemsExist()
    {
        var vm = new FavoritesViewModel();
        vm.Items.Add(new FavoriteItemViewModel("1", "website", "My Site"));
        Assert.IsTrue(vm.HasItems);
    }

    [TestMethod]
    public void TrashViewModel_HasItems_TrueWhenItemsExist()
    {
        var vm = new TrashViewModel();
        vm.Items.Add(new TrashItemViewModel("1", "website", "My Site"));
        Assert.IsTrue(vm.HasItems);
    }
    
    [TestMethod]
    public void AppListViewModel_HasItems_TrueWhenItemsExist()
    {
        var vm = new AppListViewModel();
        vm.Items.Add(new AppRowViewModel(new AppRecord("1", "App", "", "", "", "", "", "", "", Array.Empty<string>(), false, DateTimeOffset.Now, DateTimeOffset.Now, null), 0));
        Assert.IsTrue(vm.HasItems);
    }

    [TestMethod]
    public void SecureNoteListViewModel_HasItems_TrueWhenItemsExist()
    {
        var vm = new SecureNoteListViewModel();
        vm.Items.Add(new SecureNoteRowViewModel(new SecureNote("1", "Note", "", "", "", "", Array.Empty<string>(), false, DateTimeOffset.Now, DateTimeOffset.Now, null)));
        Assert.IsTrue(vm.HasItems);
    }

    [TestMethod]
    public void WebsiteListViewModel_HasItems_TrueWhenItemsExist()
    {
        var vm = new WebsiteListViewModel();
        vm.Items.Add(new WebsiteRowViewModel(new Website("1", "Web", "", Array.Empty<string>(), "", Array.Empty<string>(), false, DateTimeOffset.Now, DateTimeOffset.Now, null), 0));
        Assert.IsTrue(vm.HasItems);
    }

    [TestMethod]
    public void PasswordGeneratorViewModel_DefaultState_IsConfiguredProperly()
    {
        var vm = new PasswordGeneratorViewModel();
        Assert.AreEqual(16, vm.Length);
        Assert.IsFalse(string.IsNullOrEmpty(vm.GeneratedPassword));
        Assert.IsNotNull(vm.StrengthBrush);
        Assert.IsTrue(vm.StrengthPercent > 0);
        Assert.IsFalse(string.IsNullOrEmpty(vm.StrengthColorHex));
        Assert.IsFalse(vm.HasStatusMessage);
    }

    [TestMethod]
    public void PasswordGeneratorViewModel_Generate_GeneratesValidPasswordAndUpdatesStrength()
    {
        var vm = new PasswordGeneratorViewModel();
        vm.Length = 24;
        Assert.AreEqual(24, vm.GeneratedPassword.Length);
        Assert.IsTrue(vm.StrengthPercent >= 80);
        Assert.IsTrue(vm.Entropy > 50);
        Assert.IsNotNull(vm.StrengthBrush);
    }

    [TestMethod]
    public void PasswordGeneratorViewModel_ClearSensitiveData_ClearsPasswordAndStatus()
    {
        var vm = new PasswordGeneratorViewModel();
        Assert.IsFalse(string.IsNullOrEmpty(vm.GeneratedPassword));
        vm.ClearSensitiveData();
        Assert.AreEqual(string.Empty, vm.GeneratedPassword);
        Assert.IsFalse(vm.HasStatusMessage);
    }

    [TestMethod]
    public void SettingsViewModel_DefaultValues_AreCorrect()
    {
        var vm = new SettingsViewModel();
        Assert.AreEqual(0, vm.SelectedTabIndex);
        Assert.AreEqual(3, vm.SelectedAutoLockIndex);
        Assert.IsTrue(vm.LockOnWindowsLock);
        Assert.AreEqual(1, vm.SelectedClipboardIndex);
        Assert.IsTrue(vm.MinimizeToTrayOnClose);
        Assert.IsTrue(vm.AutoBackupOnExit);
        Assert.IsFalse(string.IsNullOrEmpty(vm.AppVersion));
        Assert.IsFalse(string.IsNullOrEmpty(vm.LicenseType));
    }

    [TestMethod]
    public void UserSettingsService_SaveAndLoad_RoundTripsAccurately()
    {
        var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "KeyHaven_Test_Settings_" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new AppPaths(tempDir);
            var service = new UserSettingsService(paths, applySystemIntegration: false);

            var settings = new UserSettings
            {
                AutoLockMinutes = 30,
                ClipboardClearSeconds = 60,
                LockOnWindowsLock = false,
                MinimizeToTrayOnClose = false,
                StartWithWindows = false,
                AutoBackupOnExit = false
            };

            service.SaveSettings(settings);

            var loaded = service.LoadSettings();
            Assert.AreEqual(30, loaded.AutoLockMinutes);
            Assert.AreEqual(60, loaded.ClipboardClearSeconds);
            Assert.IsFalse(loaded.LockOnWindowsLock);
            Assert.IsFalse(loaded.MinimizeToTrayOnClose);
            Assert.IsFalse(loaded.AutoBackupOnExit);
        }
        finally
        {
            if (System.IO.Directory.Exists(tempDir)) System.IO.Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void SettingsViewModel_PasswordChange_ValidatesInput()
    {
        var vm = new SettingsViewModel();
        vm.CurrentPassword = "";
        vm.NewPassword = "123";
        vm.ConfirmNewPassword = "456";

        vm.ChangePasswordCommand.Execute(null);

        Assert.IsFalse(vm.IsPasswordChangeSuccess);
        Assert.IsTrue(vm.PasswordChangeStatus.Contains("الحالية") || vm.PasswordChangeStatus.Contains("أولاً"));
    }
}



