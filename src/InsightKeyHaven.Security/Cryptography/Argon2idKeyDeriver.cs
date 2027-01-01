using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using Konscious.Security.Cryptography;

namespace InsightKeyHaven.Security.Cryptography;

public sealed class Argon2idKeyDeriver
{
    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "This instance method is an intentional dependency injection service seam.")]
    public byte[] DeriveKey(ReadOnlySpan<byte> password, ReadOnlySpan<byte> salt, Argon2Parameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (password.IsEmpty) throw new ArgumentException("Master password bytes must not be empty.", nameof(password));
        if (salt.Length < 16) throw new ArgumentException("Argon2 salt must be at least 16 bytes.", nameof(salt));
        if (parameters.MemorySizeKiB < 8 * 1024) throw new ArgumentOutOfRangeException(nameof(parameters));
        if (parameters.Iterations < 1) throw new ArgumentOutOfRangeException(nameof(parameters));
        if (parameters.DegreeOfParallelism < 1) throw new ArgumentOutOfRangeException(nameof(parameters));
        if (parameters.OutputLengthBytes < 32) throw new ArgumentOutOfRangeException(nameof(parameters));

        var passwordCopy = password.ToArray();
        var saltCopy = salt.ToArray();
        try
        {
            using var argon2 = new Argon2id(passwordCopy)
            {
                Salt = saltCopy,
                MemorySize = parameters.MemorySizeKiB,
                Iterations = parameters.Iterations,
                DegreeOfParallelism = parameters.DegreeOfParallelism
            };

            return argon2.GetBytes(parameters.OutputLengthBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordCopy);
            CryptographicOperations.ZeroMemory(saltCopy);
        }
    }
}
