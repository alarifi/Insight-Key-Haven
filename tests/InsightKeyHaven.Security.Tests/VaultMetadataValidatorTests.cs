using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Security.Vault;

namespace InsightKeyHaven.Security.Tests;

[TestClass]
public sealed class VaultMetadataValidatorTests
{
    [TestMethod]
    public void ValidateWithSupportedMetadataDoesNotThrow()
    {
        var metadata = CreateValidMetadata();
        VaultMetadataValidator.Validate(metadata);
    }

    [TestMethod]
    public void ValidateWithExcessiveArgonMemoryThrowsInvalidDataException()
    {
        var metadata = CreateValidMetadata(memorySizeKiB: VaultMetadataValidator.MaxMemorySizeKiB + 1);
        Assert.ThrowsExactly<InvalidDataException>(() => VaultMetadataValidator.Validate(metadata));
    }

    [TestMethod]
    public void ValidateWithUnexpectedAlgorithmThrowsInvalidDataException()
    {
        var metadata = CreateValidMetadata();
        metadata = new VaultMetadata
        {
            Kdf = new KdfMetadata
            {
                Algorithm = "UnexpectedKdf",
                Salt = metadata.Kdf.Salt,
                MemorySizeKiB = metadata.Kdf.MemorySizeKiB,
                Iterations = metadata.Kdf.Iterations,
                DegreeOfParallelism = metadata.Kdf.DegreeOfParallelism,
                OutputLengthBytes = metadata.Kdf.OutputLengthBytes
            },
            WrappedVaultKey = metadata.WrappedVaultKey
        };

        Assert.ThrowsExactly<InvalidDataException>(() => VaultMetadataValidator.Validate(metadata));
    }

    private static VaultMetadata CreateValidMetadata(int memorySizeKiB = 64 * 1024) => new()
    {
        Kdf = new KdfMetadata
        {
            Salt = new byte[16],
            MemorySizeKiB = memorySizeKiB,
            Iterations = 3,
            DegreeOfParallelism = 2,
            OutputLengthBytes = 32
        },
        WrappedVaultKey = new WrappedKeyMetadata
        {
            Nonce = new byte[AesGcmCipher.NonceSizeBytes],
            Ciphertext = new byte[AesGcmCipher.KeySizeBytes],
            Tag = new byte[AesGcmCipher.TagSizeBytes]
        }
    };
}
