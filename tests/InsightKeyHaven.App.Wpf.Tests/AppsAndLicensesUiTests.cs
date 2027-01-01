using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InsightKeyHaven.App.Wpf.ViewModels;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public class AppsAndLicensesUiTests
{
    [TestMethod]
    public void AppAccountRowViewModelPasswordMaskingAndRevealingWorksAsExpected()
    {
        var now = DateTimeOffset.UtcNow;
        var account = new AppAccount("acc1", "app1", "Main Account", "user@test.com", "usertest", "SecretPass123", "", "", "Some note", now, now, "JBSWY3DPEHPK3PXP");
        var vm = new AppAccountRowViewModel(account, null);

        Assert.AreEqual("acc1", vm.Id);
        Assert.AreEqual("Main Account", vm.Label);
        Assert.AreEqual("user@test.com", vm.Email);
        Assert.AreEqual("usertest", vm.Username);
        Assert.AreEqual("Some note", vm.Notes);
        Assert.IsTrue(vm.HasTotp);
        Assert.AreEqual("JBSWY3DPEHPK3PXP", vm.TotpSecret);

        // Masked by default
        Assert.IsFalse(vm.IsPasswordRevealed);
        Assert.AreEqual(string.Empty, vm.PasswordPlain);
        Assert.AreEqual("••••••••", vm.PasswordMasked);

        // Reveal
        vm.RevealPasswordCommand.Execute(null);
        Assert.IsTrue(vm.IsPasswordRevealed);
        Assert.AreEqual("SecretPass123", vm.PasswordPlain);

        // Hide
        vm.HidePasswordCommand.Execute(null);
        Assert.IsFalse(vm.IsPasswordRevealed);
        Assert.AreEqual(string.Empty, vm.PasswordPlain);

        // Clear sensitive
        vm.RevealPasswordCommand.Execute(null);
        vm.ClearSensitiveData();
        Assert.IsFalse(vm.IsPasswordRevealed);
    }

    [TestMethod]
    public void LicenseRowViewModelSerialMaskingAndEmailDisplayWorksProperly()
    {
        var now = DateTimeOffset.UtcNow;
        var entrySpecific = new LicenseEntry("lic1", "app1", "ADBE-1234-5678-A7X9", "ACT-9999", "Serial", LicenseStatus.Assigned, "", "", "", "", "", 1, 0, 1, now, null, null, "Official", now, now, "registered@adobe.com", EmailRequirement.Specific, "2024", "Pro");
        var vmSpecific = new LicenseRowViewModel(entrySpecific, null);

        Assert.AreEqual("lic1", vmSpecific.Id);
        Assert.AreEqual("registered@adobe.com", vmSpecific.RegisteredEmail);
        Assert.IsTrue(vmSpecific.HasRegisteredEmail);
        Assert.AreEqual("registered@adobe.com", vmSpecific.RegisteredEmailDisplay);
        Assert.AreEqual("2024", vmSpecific.Version);
        Assert.AreEqual("مفعل", vmSpecific.StatusDisplay);
        Assert.IsTrue(vmSpecific.IsActiveStatus);

        // Prefix-suffix mask
        Assert.IsFalse(vmSpecific.IsSerialRevealed);
        Assert.AreEqual("ADBE •••••••••• A7X9", vmSpecific.SerialMasked);
        Assert.AreEqual(string.Empty, vmSpecific.SerialPlain);

        // Reveal
        vmSpecific.RevealSerialCommand.Execute(null);
        Assert.IsTrue(vmSpecific.IsSerialRevealed);
        Assert.AreEqual("ADBE-1234-5678-A7X9", vmSpecific.SerialPlain);

        // Any Email requirement test
        var entryAny = new LicenseEntry("lic2", "app1", "KEY-XXXX-YYYY-ZZZZ", "", "Retail", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now, null, null, "", now, now, "", EmailRequirement.AnyEmail, "2023", "");
        var vmAny = new LicenseRowViewModel(entryAny, null);
        Assert.AreEqual("البريد: أي بريد", vmAny.RegisteredEmailDisplay);
        Assert.AreEqual("متاح", vmAny.StatusDisplay);
    }

    [TestMethod]
    public void AppSecretRowViewModelMaskingAndCommandsOperateCorrectly()
    {
        var now = DateTimeOffset.UtcNow;
        var secret = new AppSecret("sec1", "app1", "API Key", "Bearer", "secret-token-xyz-12345", "Production API", now, now);
        var vm = new AppSecretRowViewModel(secret, null);

        Assert.AreEqual("sec1", vm.Id);
        Assert.AreEqual("app1", vm.ApplicationId);
        Assert.AreEqual("API Key", vm.Label);
        Assert.AreEqual("Bearer", vm.SecretType);
        Assert.AreEqual("Production API", vm.Notes);

        Assert.IsFalse(vm.IsSecretRevealed);
        Assert.AreEqual(string.Empty, vm.SecretPlain);
        Assert.AreEqual("••••••••••••••••", vm.SecretMasked);

        vm.RevealSecretCommand.Execute(null);
        Assert.IsTrue(vm.IsSecretRevealed);
        Assert.AreEqual("secret-token-xyz-12345", vm.SecretPlain);

        vm.HideSecretCommand.Execute(null);
        Assert.IsFalse(vm.IsSecretRevealed);
        Assert.AreEqual(string.Empty, vm.SecretPlain);
    }

    [TestMethod]
    public void AppRowViewModelHoldsAccountsAndLicensesWithCountsAndExpansion()
    {
        var now = DateTimeOffset.UtcNow;
        var app = new AppRecord("app1", "Adobe Photoshop", "Adobe", "PS-2024", "Graphics", "", "", "", "", Array.Empty<string>(), false, now, now, null);
        
        var acc = new AppAccountRowViewModel(new AppAccount("acc1", "app1", "Main", "u@adobe.com", "user", "pass", "", "", "", now, now), null);
        var lic = new LicenseRowViewModel(new LicenseEntry("lic1", "app1", "ADBE-1111-2222-3333", "", "Serial", LicenseStatus.Assigned, "", "", "", "", "", 1, 0, 1, now, null, null, "", now, now, "u@adobe.com", EmailRequirement.Specific, "2024", ""), null);

        var rowVm = new AppRowViewModel(app, 1, new[] { acc }, new[] { lic }, null);

        Assert.AreEqual("app1", rowVm.Id);
        Assert.AreEqual("Adobe Photoshop", rowVm.DisplayName);
        Assert.AreEqual("Adobe • Graphics", rowVm.Description);
        Assert.AreEqual(1, rowVm.AccountCount);
        Assert.AreEqual(1, rowVm.LicenseCount);
        Assert.AreEqual(0, rowVm.SecretCount);
        Assert.IsTrue(rowVm.HasAccounts);
        Assert.IsTrue(rowVm.HasLicenses);
        Assert.IsFalse(rowVm.HasSecrets);

        // Toggle expand
        Assert.IsFalse(rowVm.IsExpanded);
        rowVm.ToggleExpandCommand.Execute(null);
        Assert.IsTrue(rowVm.IsExpanded);
        rowVm.ToggleExpandCommand.Execute(null);
        Assert.IsFalse(rowVm.IsExpanded);
    }

    [TestMethod]
    public void VendorGroupViewModelSubtitleAndToggleWorksProperly()
    {
        var group = new VendorGroupViewModel("Adobe", new[] {
            new AppRowViewModel(new AppRecord("1", "Photoshop", "Adobe", "", "", "", "", "", "", Array.Empty<string>(), false, DateTimeOffset.Now, DateTimeOffset.Now, null), 0),
            new AppRowViewModel(new AppRecord("2", "Illustrator", "Adobe", "", "", "", "", "", "", Array.Empty<string>(), false, DateTimeOffset.Now, DateTimeOffset.Now, null), 0)
        });

        Assert.AreEqual("Adobe", group.VendorName);
        Assert.AreEqual("2 منتجات", group.Subtitle);
        Assert.IsTrue(group.IsExpanded);
        group.ToggleExpandCommand.Execute(null);
        Assert.IsFalse(group.IsExpanded);
    }
}
