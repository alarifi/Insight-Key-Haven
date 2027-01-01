using System.Security.Cryptography;
using InsightKeyHaven.Security.Cryptography;

namespace InsightKeyHaven.Security.Tests;

[TestClass]
public sealed class Argon2idKeyDeriverTests
{
    [TestMethod]
    public void DeriveKeySamePasswordAndSaltReturnsSameKey()
    {
        var deriver = new Argon2idKeyDeriver();
        var password = "Correct Horse Battery Staple"u8.ToArray();
        var salt = RandomNumberGenerator.GetBytes(16);
        var parameters = Argon2Parameters.TestProfile;

        var a = deriver.DeriveKey(password, salt, parameters);
        var b = deriver.DeriveKey(password, salt, parameters);

        CollectionAssert.AreEqual(a, b);
        Assert.AreEqual(32, a.Length);
    }

    [TestMethod]
    public void DeriveKeyDifferentSaltReturnsDifferentKey()
    {
        var deriver = new Argon2idKeyDeriver();
        var password = "Correct Horse Battery Staple"u8.ToArray();
        var parameters = Argon2Parameters.TestProfile;

        var a = deriver.DeriveKey(password, RandomNumberGenerator.GetBytes(16), parameters);
        var b = deriver.DeriveKey(password, RandomNumberGenerator.GetBytes(16), parameters);

        Assert.IsFalse(a.SequenceEqual(b));
    }
}
