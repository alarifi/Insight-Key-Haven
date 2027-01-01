namespace InsightKeyHaven.Security.Cryptography;

public sealed record Argon2Parameters(int MemorySizeKiB, int Iterations, int DegreeOfParallelism, int OutputLengthBytes)
{
    public static Argon2Parameters Default { get; } = new(
        MemorySizeKiB: 64 * 1024,
        Iterations: 3,
        DegreeOfParallelism: Math.Clamp(Environment.ProcessorCount, 1, 4),
        OutputLengthBytes: 32);

    // Deliberately lightweight for unit tests only. Never persist this profile for a real vault.
    public static Argon2Parameters TestProfile { get; } = new(
        MemorySizeKiB: 8 * 1024,
        Iterations: 1,
        DegreeOfParallelism: 1,
        OutputLengthBytes: 32);
}
