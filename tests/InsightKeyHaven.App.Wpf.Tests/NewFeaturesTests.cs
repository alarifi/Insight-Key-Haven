using System;
using InsightKeyHaven.App.Wpf.ViewModels;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public class NewFeaturesTests
{
    [TestMethod]
    public void DocumentsViewModel_DesignerConstructor_InitializesCorrectly()
    {
        var vm = new DocumentsViewModel();
        Assert.IsNotNull(vm.Items);
        Assert.IsNotNull(vm.AvailableTags);
        Assert.AreEqual("الكل", vm.SelectedTag);
        Assert.IsNotNull(vm.AddDocumentCommand);
        Assert.IsNotNull(vm.ExportDocumentCommand);
        Assert.IsNotNull(vm.DeleteDocumentCommand);

        vm.SearchText = "passport";
        Assert.IsTrue(vm.HasSearchText);
        vm.ClearSearchCommand.Execute(null);
        Assert.IsFalse(vm.HasSearchText);

        vm.SelectTagCommand.Execute("#شهادات");
        Assert.AreEqual("#شهادات", vm.SelectedTag);
    }

    [TestMethod]
    public void WebsiteDetailViewModel_TotpSecret_ClearedOnSensitiveDataClear()
    {
        var vm = new WebsiteDetailViewModel(null!, null!, () => { });
        vm.NewTotpSecret = "JBSWY3DPEHPK3PXP";
        vm.NewPassword = "SuperSecretPassword123";

        Assert.AreEqual("JBSWY3DPEHPK3PXP", vm.NewTotpSecret);
        Assert.AreEqual("SuperSecretPassword123", vm.NewPassword);

        vm.ClearSensitiveData();

        Assert.AreEqual(string.Empty, vm.NewTotpSecret);
        Assert.AreEqual(string.Empty, vm.NewPassword);
    }

    [TestMethod]
    public void BackupCenterViewModel_FastUnlockProperties_Initialized()
    {
        var vm = new BackupCenterViewModel();
        Assert.IsNotNull(vm.GenerateEmergencyKitCommand);
        Assert.IsNotNull(vm.EnableFastUnlockCommand);
        Assert.IsNotNull(vm.DisableFastUnlockCommand);

        vm.FastUnlockPassword = "MyPassword123";
        vm.ClearSensitiveData();
        Assert.AreEqual(string.Empty, vm.FastUnlockPassword);
    }
}
