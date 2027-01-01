using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace InsightKeyHaven.Security.Cryptography;

public sealed class AesGcmCipher
{
    public const int KeySizeBytes = 32;
    public const int NonceSizeBytes = 12;
    public const int TagSizeBytes = 16;

    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "This instance method is an intentional dependency injection service seam.")]
    public AesGcmEnvelope Encrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData = default)
    {
        ValidateKey(key);
        var nonce = RandomNumberGenerator.GetBytes(NonceSizeBytes);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagSizeBytes];

        using var aes = new AesGcm(key, TagSizeBytes);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);

        return new AesGcmEnvelope
        {
            Nonce = nonce,
            Ciphertext = ciphertext,
            Tag = tag
        };
    }

    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "This instance method is an intentional dependency injection service seam.")]
    public byte[] Decrypt(ReadOnlySpan<byte> key, AesGcmEnvelope envelope, ReadOnlySpan<byte> associatedData = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ValidateKey(key);
        if (envelope.Nonce.Length != NonceSizeBytes)
            throw new CryptographicException($"Invalid nonce length: {envelope.Nonce.Length}.");
        if (envelope.Tag.Length != TagSizeBytes)
            throw new CryptographicException($"Invalid authentication tag length: {envelope.Tag.Length}.");

        var plaintext = new byte[envelope.Ciphertext.Length];
        try
        {
            using var aes = new AesGcm(key, TagSizeBytes);
            aes.Decrypt(envelope.Nonce, envelope.Ciphertext, envelope.Tag, plaintext, associatedData);
            return plaintext;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(plaintext);
            throw;
        }
    }

    private static void ValidateKey(ReadOnlySpan<byte> key)
    {
        if (key.Length != KeySizeBytes)
            throw new CryptographicException($"AES-256-GCM requires a {KeySizeBytes}-byte key.");
    }
}
