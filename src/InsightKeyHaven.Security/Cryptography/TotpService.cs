using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace InsightKeyHaven.Security.Cryptography;

public static class TotpService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static bool IsValidSecret(string? base32Secret)
    {
        if (string.IsNullOrWhiteSpace(base32Secret)) return false;
        var clean = CleanSecret(base32Secret);
        if (clean.Length < 4) return false;
        foreach (char c in clean)
        {
            if (!Base32Alphabet.Contains(c, StringComparison.Ordinal)) return false;
        }
        return true;
    }

    [SuppressMessage("Security", "CA5350:Do Not Use Weak Cryptographic Algorithms", Justification = "HMAC-SHA1 is required by RFC 6238 for standard TOTP authentication")]
    public static string GenerateCode(string base32Secret, DateTimeOffset? time = null, int stepSeconds = 30, int digits = 6)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(base32Secret);

        if (!IsValidSecret(base32Secret))
        {
            throw new ArgumentException("Invalid Base32 TOTP secret.", nameof(base32Secret));
        }

        byte[] secretBytes = Base32Decode(CleanSecret(base32Secret));
        if (secretBytes.Length == 0) return string.Empty;

        long unixTime = (time ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        long counter = unixTime / stepSeconds;

        byte[] counterBytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(counterBytes);
        }

        using var hmac = new HMACSHA1(secretBytes);
        byte[] hash = hmac.ComputeHash(counterBytes);

        int offset = hash[^1] & 0x0F;
        int binaryCode = ((hash[offset] & 0x7F) << 24)
                       | ((hash[offset + 1] & 0xFF) << 16)
                       | ((hash[offset + 2] & 0xFF) << 8)
                       | (hash[offset + 3] & 0xFF);

        int modulo = (int)Math.Pow(10, digits);
        int otp = binaryCode % modulo;

        return otp.ToString(new string('0', digits), CultureInfo.InvariantCulture);
    }

    public static int GetRemainingSeconds(int stepSeconds = 30)
    {
        long seconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        int rem = stepSeconds - (int)(seconds % stepSeconds);
        return rem <= 0 ? stepSeconds : rem;
    }

    public static string FormatCodeForDisplay(string code)
    {
        if (string.IsNullOrEmpty(code)) return string.Empty;
        if (code.Length == 6)
        {
            return $"{code[..3]} {code[3..]}";
        }
        return code;
    }

    private static string CleanSecret(string secret)
    {
        return secret.Replace(" ", "", StringComparison.Ordinal)
                     .Replace("-", "", StringComparison.Ordinal)
                     .Trim()
                     .ToUpperInvariant();
    }

    private static byte[] Base32Decode(string input)
    {
        input = input.TrimEnd('=');
        if (input.Length == 0) return Array.Empty<byte>();

        int byteCount = input.Length * 5 / 8;
        byte[] returnArray = new byte[byteCount];

        byte curByte = 0, bitsRemaining = 8;
        int arrayIndex = 0;

        foreach (char c in input)
        {
            int cValue = Base32Alphabet.IndexOf(c, StringComparison.Ordinal);
            if (cValue < 0) continue;

            if (bitsRemaining > 5)
            {
                int mask = cValue << (bitsRemaining - 5);
                curByte = (byte)(curByte | mask);
                bitsRemaining -= 5;
            }
            else
            {
                int mask = cValue >> (5 - bitsRemaining);
                curByte = (byte)(curByte | mask);
                if (arrayIndex < returnArray.Length)
                {
                    returnArray[arrayIndex++] = curByte;
                }
                curByte = (byte)((cValue << (3 + bitsRemaining)) & 0xFF);
                bitsRemaining += 3;
            }
        }

        if (arrayIndex < returnArray.Length)
        {
            returnArray[arrayIndex] = curByte;
        }

        return returnArray;
    }
}
