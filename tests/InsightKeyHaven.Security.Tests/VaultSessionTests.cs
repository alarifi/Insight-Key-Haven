using System.Security.Cryptography;
using InsightKeyHaven.Security.Vault;

namespace InsightKeyHaven.Security.Tests;

[TestClass]
public sealed class VaultSessionTests
{
    [TestMethod]
    public void LockRemovesAccessibleVaultKey()
    {
        using var session = new VaultSession();
        var key = RandomNumberGenerator.GetBytes(32);
        session.Unlock(key);
        Assert.IsTrue(session.IsUnlocked);

        session.Lock();

        Assert.IsFalse(session.IsUnlocked);
        Assert.ThrowsExactly<InvalidOperationException>(() => session.CopyKey());
    }
}
