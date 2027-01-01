using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.App.Wpf.ViewModels;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.ImportExport;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public class BrandAndLicenseKeyTests
{
    [TestMethod]
    public void ProductTitleNormalizerVendorInferenceRecognizesKnownVendors()
    {
        var resultAdobe = ProductTitleNormalizer.Normalize("Adobe Photoshop 2024");
        Assert.AreEqual("Adobe", resultAdobe.Vendor);
        Assert.AreEqual("Photoshop", resultAdobe.ApplicationName);
        Assert.AreEqual("2024", resultAdobe.Version);

        var resultAiseesoft = ProductTitleNormalizer.Normalize("Aiseesoft Screen Recorder v10");
        Assert.AreEqual("Aiseesoft", resultAiseesoft.Vendor);

        var resultEaseus = ProductTitleNormalizer.Normalize("EaseUS Data Recovery Wizard");
        Assert.AreEqual("EaseUS", resultEaseus.Vendor);

        var resultSoftOrbits = ProductTitleNormalizer.Normalize("SoftOrbits Photo Retoucher");
        Assert.AreEqual("SoftOrbits", resultSoftOrbits.Vendor);

        var resultUnknown = ProductTitleNormalizer.Normalize("Some Generic Utility Tool 3.0");
        Assert.IsTrue(string.IsNullOrEmpty(resultUnknown.Vendor));
    }

    [TestMethod]
    public void ProgramLicenseGroupLazyLoadsKeysOnlyUponExpansion()
    {
        var now = DateTimeOffset.UtcNow;
        var app = new AppRecord("app-lazy-1", "Aiseesoft Video Converter", "Aiseesoft", "AVC-1", "فيديو", "", "", "", "محول فيديو ممتاز", Array.Empty<string>(), false, now, now, null);

        var lic1 = new LicenseEntry("lic-1", "app-lazy-1", "XXXX-YYYY-ZZZZ-1111", "", "Retail", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now, null, null, "", now, now, "user@example.com", EmailRequirement.Specific, "2024", "", "License Key");
        var lic2 = new LicenseEntry("lic-2", "app-lazy-1", "AAAA-BBBB-CCCC-2222", "", "Giveaway", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now, null, null, "", now, now, "", EmailRequirement.AnyEmail, "2024", "", "Product Key");

        var group = new ProgramLicenseGroupViewModel(app, "Aiseesoft", "محول فيديو ممتاز", new[] { lic1, lic2 });

        // Initially collapsed: Keys must not be materialized
        Assert.IsFalse(group.IsExpanded);
        Assert.AreEqual(2, group.KeyCount);
        Assert.AreEqual(0, group.Keys.Count);

        // Expand: Keys should now be materialized
        group.IsExpanded = true;
        Assert.AreEqual(2, group.Keys.Count);
        Assert.AreEqual("lic-1", group.Keys[0].Id);
        Assert.AreEqual("License Key", group.Keys[0].KeyType);
        Assert.AreEqual("Retail", group.Keys[0].LicenseChannel);

        // Collapse again: Keys remain materialized (already cached)
        group.IsExpanded = false;
        Assert.AreEqual(2, group.Keys.Count);
    }

    [TestMethod]
    public void KeyRowViewModelSeparatesKeyTypeAndLicenseChannelCorrectly()
    {
        var now = DateTimeOffset.UtcNow;

        // Case 1: Explicit KeyType and Edition provided
        var entry1 = new LicenseEntry("k1", "app1", "1234-5678-9012-3456", "ACT-CODE", "Giveaway", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now, null, null, "Note 1", now, now, "buyer@mail.com", EmailRequirement.Specific, "v12", "Pro", "Serial");
        var vm1 = new KeyRowViewModel(entry1, 1, null);
        Assert.AreEqual("Serial", vm1.KeyType);
        Assert.AreEqual("Giveaway", vm1.LicenseChannel);
        Assert.AreEqual("buyer@mail.com", vm1.RegisteredEmailDisplay);
        Assert.AreEqual("v12", vm1.Version);

        // Case 2: Legacy fallback where KeyType was stored in LicenseType field
        var entry2 = new LicenseEntry("k2", "app1", "AAAA-BBBB-CCCC-DDDD", "", "Product Key", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now, null, null, "", now, now, "", EmailRequirement.AnyEmail, "2024", "Retail");
        var vm2 = new KeyRowViewModel(entry2, 1, null);
        Assert.AreEqual("Product Key", vm2.KeyType);
        Assert.AreEqual("Retail", vm2.LicenseChannel);
        Assert.AreEqual("أي بريد", vm2.RegisteredEmailDisplay);

        // Case 3: Required Email option: NotRequired
        var entry3 = new LicenseEntry("k3", "app1", "CODE-9999", "", "Retail", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now, null, null, "", now, now, "", EmailRequirement.NotRequired, "1.0", "");
        var vm3 = new KeyRowViewModel(entry3, 1, null);
        Assert.AreEqual("غير مطلوب", vm3.RegisteredEmailDisplay);
    }

    [TestMethod]
    public void KeyRowViewModelMaskingAndToggleOperatesProperly()
    {
        var now = DateTimeOffset.UtcNow;
        var entry = new LicenseEntry("k1", "app1", "ABCD-1234-5678-WXYZ", "", "Retail", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now, null, null, "", now, now, "", EmailRequirement.NotRequired, "2024", "", "Serial");
        var vm = new KeyRowViewModel(entry, 1, null);

        // Masked by default
        Assert.IsFalse(vm.IsRevealed);
        Assert.AreEqual("ABCD-••••-••••-WXYZ", vm.DisplayKey);

        // Toggle reveal
        vm.RevealKeyCommand.Execute(null);
        Assert.IsTrue(vm.IsRevealed);
        Assert.AreEqual("ABCD-1234-5678-WXYZ", vm.DisplayKey);

        // Toggle hide
        vm.RevealKeyCommand.Execute(null);
        Assert.IsFalse(vm.IsRevealed);
        Assert.AreEqual("ABCD-••••-••••-WXYZ", vm.DisplayKey);

        // Clear sensitive
        vm.RevealKeyCommand.Execute(null);
        Assert.IsTrue(vm.IsRevealed);
        vm.ClearSensitiveData();
        Assert.IsFalse(vm.IsRevealed);
    }

    [TestMethod]
    public void LicenseListViewModelSampleDataInitializesWithKnownBrandsAndUncategorized()
    {
        var vm = new LicenseListViewModel();

        Assert.IsTrue(vm.HasItems);
        Assert.IsTrue(vm.BrandGroups.Count >= 4);

        // Verify known brands exist in the collection
        var brandNames = vm.BrandGroups.Select(b => b.BrandName).ToList();
        CollectionAssert.Contains(brandNames, "Adobe");
        CollectionAssert.Contains(brandNames, "Microsoft");
        CollectionAssert.Contains(brandNames, "Aiseesoft");
        CollectionAssert.Contains(brandNames, "غير مصنف");

        // Verify Filter dropdowns are populated
        CollectionAssert.Contains(vm.Brands.ToList(), "كل العلامات");
        CollectionAssert.Contains(vm.Brands.ToList(), "Adobe");
        CollectionAssert.Contains(vm.Programs.ToList(), "كل البرامج");
    }

    [TestMethod]
    public void LicenseListViewModelManualBrandAssignmentReorganizesInstantly()
    {
        var now = DateTimeOffset.UtcNow;
        var app = new AppRecord("app-change-1", "Custom Tool", "OldVendor", "", "أدوات", "", "", "", "", Array.Empty<string>(), false, now, now, null);
        var progVm = new ProgramLicenseGroupViewModel(app, "OldVendor", "أدوات", null);

        var vm = new LicenseListViewModel();

        // Target program for brand change
        vm.TargetProgramForBrandChange = progVm;
        vm.SelectedNewBrand = "جديد...";
        vm.CustomNewBrandName = "BrandX";

        // Execute ConfirmChangeBrandCommand
        vm.ConfirmChangeBrandCommand.Execute(null);

        // Program's brand should be updated immediately
        Assert.AreEqual("BrandX", progVm.BrandName);
        Assert.IsFalse(vm.ShowChangeBrandModal);
    }

    [TestMethod]
    public void LicenseListViewModelAddBrandCommandExpandsAvailableBrands()
    {
        var vm = new LicenseListViewModel();

        vm.OpenAddBrandCommand.Execute(null);
        Assert.IsTrue(vm.ShowAddBrandModal);

        vm.NewBrandName = "Symantec";
        vm.ConfirmAddBrandCommand.Execute(null);

        Assert.IsFalse(vm.ShowAddBrandModal);
        CollectionAssert.Contains(vm.Brands.ToList(), "Symantec");
        CollectionAssert.Contains(vm.AvailableBrands.ToList(), "Symantec");
    }

    [TestMethod]
    public void MainWindowViewModelCachedNavigationProvidesZeroDelayAndStability()
    {
        // Setup mock / default MainWindowViewModel
        var mainVm = new MainWindowViewModel();

        // Initial navigation
        mainVm.NavigateToLicenses();
        Assert.AreEqual(NavigationSection.Licenses, mainVm.CurrentSection);
        var licensesVmFirst = mainVm.CurrentViewModel;
        Assert.IsNotNull(licensesVmFirst);

        // Switch to Apps
        mainVm.NavigateToApps();
        Assert.AreEqual(NavigationSection.Applications, mainVm.CurrentSection);
        var appsVmFirst = mainVm.CurrentViewModel;
        Assert.IsNotNull(appsVmFirst);
        Assert.AreNotSame(licensesVmFirst, appsVmFirst);

        // Switch back to Licenses - should be exact same cached instance
        mainVm.NavigateToLicenses();
        Assert.AreEqual(NavigationSection.Licenses, mainVm.CurrentSection);
        Assert.AreSame(licensesVmFirst, mainVm.CurrentViewModel);

        // Rapid stress switching (50 switches)
        for (int i = 0; i < 50; i++)
        {
            if (i % 3 == 0)
                mainVm.NavigateToLicenses();
            else if (i % 3 == 1)
                mainVm.NavigateToApps();
            else
                mainVm.NavigateToDashboard();
        }

        Assert.IsNotNull(mainVm.CurrentViewModel);
    }

    [TestMethod]
    public void NormalizeDisplayProgramNameStripsPrefixAndSuffixNonDestructively()
    {
        // Case 1: Prefix with separator
        Assert.AreEqual("FoneTrans", ProgramLicenseGroupViewModel.NormalizeDisplayProgramName("Aiseesoft FoneTrans", "Aiseesoft"));
        Assert.AreEqual("Screen Recorder", ProgramLicenseGroupViewModel.NormalizeDisplayProgramName("Aiseesoft - Screen Recorder", "Aiseesoft"));
        Assert.AreEqual("Photoshop 2024", ProgramLicenseGroupViewModel.NormalizeDisplayProgramName("Adobe Photoshop 2024", "Adobe"));

        // Case 2: Suffix
        Assert.AreEqual("4K Converter", ProgramLicenseGroupViewModel.NormalizeDisplayProgramName("4K Converter Aiseesoft", "Aiseesoft"));
        Assert.AreEqual("PDF Editor", ProgramLicenseGroupViewModel.NormalizeDisplayProgramName("PDF Editor - EaseUS", "EaseUS"));

        // Case 3: Identity / Exact Match - must NOT strip to empty
        Assert.AreEqual("Aiseesoft", ProgramLicenseGroupViewModel.NormalizeDisplayProgramName("Aiseesoft", "Aiseesoft"));

        // Case 4: Unrelated brand
        Assert.AreEqual("Office 365", ProgramLicenseGroupViewModel.NormalizeDisplayProgramName("Office 365", "Google"));

        // Case 5: Empty / Null brand or name
        Assert.AreEqual("Tool", ProgramLicenseGroupViewModel.NormalizeDisplayProgramName("Tool", ""));
        Assert.AreEqual("Tool", ProgramLicenseGroupViewModel.NormalizeDisplayProgramName("Tool", "غير مصنف"));

        // Verify that RawProgramName remains intact on ViewModel
        var now = DateTimeOffset.UtcNow;
        var app = new AppRecord("app-norm-1", "Aiseesoft FoneTrans", "Aiseesoft", "", "Utility", "", "", "", "", Array.Empty<string>(), false, now, now, null);
        var vm = new ProgramLicenseGroupViewModel(app, "Aiseesoft");

        Assert.AreEqual("FoneTrans", vm.ProgramName);
        Assert.AreEqual("Aiseesoft FoneTrans", vm.RawProgramName);
    }

    [TestMethod]
    public async Task BrandAndProgramIconCustomizationMaintainsFallbackAndPersistence()
    {
        var iconService = LocalIconService.Default;
        Assert.IsNotNull(iconService);

        // 1. Initial State: No custom icon for Brand
        string testBrand = string.Concat("TestBrand_", Guid.NewGuid().ToString("N").AsSpan(0, 6));
        Assert.IsNull(iconService.GetBrandIconPath(testBrand));

        // Create a dummy image file for test
        string tempDir = Path.Combine(Path.GetTempPath(), "KeyHavenTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string tempImageFile = Path.Combine(tempDir, "test_logo.png");
        // Simple valid 1x1 transparent PNG bytes
        byte[] pngBytes = new byte[] {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D,
            0x49, 0x48, 0x44, 0x52, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
            0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89, 0x00, 0x00, 0x00,
            0x0A, 0x49, 0x44, 0x41, 0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
            0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00, 0x00, 0x00, 0x00, 0x49,
            0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
        };
        await File.WriteAllBytesAsync(tempImageFile, pngBytes);

        try
        {
            // 2. Set custom icon for Brand
            await iconService.SetBrandCustomIconFromFileAsync(testBrand, tempImageFile);
            string? savedBrandPath = iconService.GetBrandIconPath(testBrand);
            Assert.IsNotNull(savedBrandPath);
            Assert.IsTrue(File.Exists(savedBrandPath));

            // Verify Brand ViewModel reflects custom icon
            var brandVm = new BrandLicenseGroupViewModel(testBrand, Enumerable.Empty<ProgramLicenseGroupViewModel>());
            Assert.IsTrue(brandVm.HasCustomIcon);
            Assert.IsNotNull(brandVm.CustomIconPath);

            // 3. Remove custom icon for Brand
            iconService.RemoveBrandCustomIcon(testBrand);
            brandVm.RefreshIcon();
            Assert.IsFalse(brandVm.HasCustomIcon);
            Assert.IsNull(brandVm.CustomIconPath);

            // 4. Save custom icon for Program
            string iconKey = await iconService.SaveCustomIconFromFileAsync(tempImageFile);
            Assert.IsFalse(string.IsNullOrWhiteSpace(iconKey));

            var now = DateTimeOffset.UtcNow;
            var appWithIcon = new AppRecord("app-icon-1", "Cool Tool", testBrand, "", "Utility", "", "", "", "", Array.Empty<string>(), false, now, now, null, iconKey);
            var progVm = new ProgramLicenseGroupViewModel(appWithIcon, testBrand);

            Assert.IsTrue(progVm.HasCustomIcon);
            Assert.IsNotNull(progVm.CustomIconPath);

            // 5. App with no icon key falls back to monogram
            var appWithoutIcon = new AppRecord("app-icon-2", "Cool Tool", testBrand, "", "Utility", "", "", "", "", Array.Empty<string>(), false, now, now, null, null);
            var progVmNoIcon = new ProgramLicenseGroupViewModel(appWithoutIcon, testBrand);

            Assert.IsFalse(progVmNoIcon.HasCustomIcon);
            Assert.IsNull(progVmNoIcon.CustomIconPath);
            Assert.AreEqual("CO", progVmNoIcon.AppBadgeText);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
    }
}
