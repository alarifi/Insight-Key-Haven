namespace InsightKeyHaven.Security.Cryptography;

public sealed class AesGcmEnvelope
{
    public required byte[] Nonce { get; init; }
    public required byte[] Ciphertext { get; init; }
    public required byte[] Tag { get; init; }
}
