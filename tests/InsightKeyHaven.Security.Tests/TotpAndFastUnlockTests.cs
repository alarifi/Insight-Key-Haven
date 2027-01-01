using System.IO;
using System.Text;
using System;
using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Security.Vault;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.Security.Tests;

[TestClass]
public sealed class TotpAndFastUnlockTests
{
    [TestMethod]
    public void TotpGenerateCodeReturnsSixDigitFormattedString()
    {
        var secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
        var code = TotpService.GenerateCode(secret);

        Assert.IsNotNull(code);
        Assert.AreEqual(6, code.Length);
        Assert.IsTrue(int.TryParse(code, out _));

        var formatted = TotpService.FormatCodeForDisplay(code);
        Assert.AreEqual(7, formatted.Length);
        Assert.AreEqual(' ', formatted[3]);
    }

    [TestMethod]
    public void TotpGetRemainingSecondsReturnsValidRange()
    {
        var remaining = TotpService.GetRemainingSeconds();
        Assert.IsTrue(remaining >= 1 && remaining <= 30);
    }

    [TestMethod]
    public void TotpInvalidBase32ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => TotpService.GenerateCode("!@#$%^&*()"));
    }

    [TestMethod]
    public void FastUnlockSaveAndRetrieveRoundTripsSuccessfully()
    {
        var testPw = "TestMasterPassword_12345!@#";
        string root = Path.Combine(Path.GetTempPath(), "KeyHavenSecurityTests", Guid.NewGuid().ToString("N"));
        try
        {
            var saved = FastUnlockStorage.TrySaveCredential(testPw, root);
            Assert.IsTrue(saved);
            Assert.IsTrue(FastUnlockStorage.IsFastUnlockConfigured(root));

            var retrieved = FastUnlockStorage.TryRetrieveCredential(out var pwd, root);
            Assert.IsTrue(retrieved);
            Assert.AreEqual(testPw, pwd);
        }
        finally
        {
            FastUnlockStorage.DisableFastUnlock(root);
        }

        Assert.IsFalse(FastUnlockStorage.IsFastUnlockConfigured(root));
        Assert.IsFalse(FastUnlockStorage.TryRetrieveCredential(out _, root));
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
    [TestMethod]
    public void FastUnlockPayloadIsVersionedAndTamperFailsClosed()
    {
        string root = Path.Combine(Path.GetTempPath(), "KeyHavenSecurityTests", Guid.NewGuid().ToString("N"));
        try
        {
            Assert.IsTrue(FastUnlockStorage.TrySaveCredential("SyntheticPasswordOnly!", root));
            string path = Path.Combine(root, "fastunlock.dat");
            byte[] bytes = File.ReadAllBytes(path);
            Assert.IsTrue(bytes.AsSpan().StartsWith("IKHFAST2"u8));
            Assert.IsFalse(Encoding.UTF8.GetString(bytes).Contains("SyntheticPasswordOnly!", StringComparison.Ordinal));
            bytes[^1] ^= 0x01;
            File.WriteAllBytes(path, bytes);
            Assert.IsFalse(FastUnlockStorage.TryRetrieveCredential(out _, root));
            File.WriteAllBytes(path, new byte[100]);
            Assert.IsFalse(FastUnlockStorage.TryRetrieveCredential(out _, root));
            Assert.IsFalse(FastUnlockStorage.IsFastUnlockConfigured(root));
            CollectionAssert.AreEqual(new byte[100], File.ReadAllBytes(path));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
