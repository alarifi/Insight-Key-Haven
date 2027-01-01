using System;
using System.Security.Cryptography;
using System.Text;
using InsightKeyHaven.Core.Security;

namespace InsightKeyHaven.Security.Cryptography;

public static class CryptoRandomPasswordGenerator
{
    private const string UpperChars = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string UpperAmbiguous = "IO";
    private const string LowerChars = "abcdefghijkmnopqrstuvwxyz";
    private const string LowerAmbiguous = "l";
    private const string DigitChars = "23456789";
    private const string DigitAmbiguous = "01";
    private const string SymbolChars = "!@#$%^&*()_+-=[]{}|;:,.<>?";

    public static string Generate(PasswordGeneratorOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        int length = Math.Clamp(options.Length, 8, 128);

        var upper = options.ExcludeAmbiguous ? UpperChars : UpperChars + UpperAmbiguous;
        var lower = options.ExcludeAmbiguous ? LowerChars : LowerChars + LowerAmbiguous;
        var digits = options.ExcludeAmbiguous ? DigitChars : DigitChars + DigitAmbiguous;
        var symbols = SymbolChars;

        var charPool = new StringBuilder();
        var requiredCategories = new StringBuilder();

        if (options.IncludeUppercase)
        {
            charPool.Append(upper);
            requiredCategories.Append(GetRandomChar(upper));
        }

        if (options.IncludeLowercase)
        {
            charPool.Append(lower);
            requiredCategories.Append(GetRandomChar(lower));
        }

        if (options.IncludeNumbers)
        {
            charPool.Append(digits);
            requiredCategories.Append(GetRandomChar(digits));
        }

        if (options.IncludeSymbols)
        {
            charPool.Append(symbols);
            requiredCategories.Append(GetRandomChar(symbols));
        }

        if (charPool.Length == 0)
        {
            // Fallback safe default
            charPool.Append(lower).Append(digits);
        }

        var pool = charPool.ToString();
        var result = new char[length];

        for (int i = 0; i < length; i++)
        {
            result[i] = GetRandomChar(pool);
        }

        // Guarantee presence of selected categories
        var required = requiredCategories.ToString();
        for (int i = 0; i < required.Length && i < length; i++)
        {
            int replaceIndex = RandomNumberGenerator.GetInt32(length);
            result[replaceIndex] = required[i];
        }

        // Shuffle using Fisher-Yates with CSPRNG
        for (int i = length - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (result[i], result[j]) = (result[j], result[i]);
        }

        return new string(result);
    }

    private static char GetRandomChar(string source)
    {
        int index = RandomNumberGenerator.GetInt32(source.Length);
        return source[index];
    }
}
