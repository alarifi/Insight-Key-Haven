using System.Security.Cryptography;
using InsightKeyHaven.Security.Cryptography;

namespace InsightKeyHaven.Security.Tests;

[TestClass]
public sealed class AesGcmCipherTests
{
    [TestMethod]
    public void EncryptThenDecryptRoundTripsPlaintext()
    {
        var cipher = new AesGcmCipher();
        var key = RandomNumberGenerator.GetBytes(AesGcmCipher.KeySizeBytes);
        var plaintext = "سر تجريبي لا يجب تخزينه كنص واضح"u8.ToArray();
        var envelope = cipher.Encrypt(key, plaintext, "test:v1"u8);

        var result = cipher.Decrypt(key, envelope, "test:v1"u8);

        CollectionAssert.AreEqual(plaintext, result);
        Assert.AreEqual(AesGcmCipher.NonceSizeBytes, envelope.Nonce.Length);
        Assert.AreEqual(AesGcmCipher.TagSizeBytes, envelope.Tag.Length);
    }

    [TestMethod]
    public void DecryptWithWrongKeyThrowsCryptographicException()
    {
        var cipher = new AesGcmCipher();
        var key = RandomNumberGenerator.GetBytes(AesGcmCipher.KeySizeBytes);
        var wrongKey = RandomNumberGenerator.GetBytes(AesGcmCipher.KeySizeBytes);
        var envelope = cipher.Encrypt(key, "secret"u8, "test:v1"u8);

        Assert.Throws<CryptographicException>(() =>
            cipher.Decrypt(wrongKey, envelope, "test:v1"u8));
    }

    [TestMethod]
    public void DecryptAfterCiphertextTamperThrowsCryptographicException()
    {
        var cipher = new AesGcmCipher();
        var key = RandomNumberGenerator.GetBytes(AesGcmCipher.KeySizeBytes);
        var envelope = cipher.Encrypt(key, "secret"u8, "test:v1"u8);
        envelope.Ciphertext[0] ^= 0x01;

        Assert.Throws<CryptographicException>(() =>
            cipher.Decrypt(key, envelope, "test:v1"u8));
    }

    [TestMethod]
    public void DecryptAfterTagTamperThrowsCryptographicException()
    {
        var cipher = new AesGcmCipher();
        var key = RandomNumberGenerator.GetBytes(AesGcmCipher.KeySizeBytes);
        var envelope = cipher.Encrypt(key, "secret"u8, "test:v1"u8);
        envelope.Tag[0] ^= 0x01;

        Assert.Throws<CryptographicException>(() =>
            cipher.Decrypt(key, envelope, "test:v1"u8));
    }

    [TestMethod]
    public void EncryptUsesUniqueNonceForEachCall()
    {
        var cipher = new AesGcmCipher();
        var key = RandomNumberGenerator.GetBytes(AesGcmCipher.KeySizeBytes);

        var first = cipher.Encrypt(key, "same"u8, "test:v1"u8);
        var second = cipher.Encrypt(key, "same"u8, "test:v1"u8);

        Assert.IsFalse(first.Nonce.SequenceEqual(second.Nonce));
    }
}
