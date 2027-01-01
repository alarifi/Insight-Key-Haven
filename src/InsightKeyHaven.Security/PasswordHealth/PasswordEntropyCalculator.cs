using System;
using System.Collections.Generic;
using InsightKeyHaven.Core.Security;

namespace InsightKeyHaven.Security.PasswordHealth;

public static class PasswordEntropyCalculator
{
    public static double CalculateEntropy(string? password)
    {
        if (string.IsNullOrEmpty(password))
            return 0.0;

        int poolSize = 0;
        bool hasLower = false;
        bool hasUpper = false;
        bool hasDigit = false;
        bool hasSymbol = false;

        foreach (char c in password)
        {
            if (char.IsLower(c)) hasLower = true;
            else if (char.IsUpper(c)) hasUpper = true;
            else if (char.IsDigit(c)) hasDigit = true;
            else hasSymbol = true;
        }

        if (hasLower) poolSize += 26;
        if (hasUpper) poolSize += 26;
        if (hasDigit) poolSize += 10;
        if (hasSymbol) poolSize += 33;

        if (poolSize == 0)
            return 0.0;

        // Entropy = L * log2(poolSize)
        return password.Length * Math.Log2(poolSize);
    }

    public static PasswordStrength EvaluateStrength(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 6)
            return PasswordStrength.VeryWeak;

        double entropy = CalculateEntropy(password);

        if (password.Length < 8 || entropy < 40)
            return PasswordStrength.Weak;

        if (password.Length < 12 || entropy < 60)
            return PasswordStrength.Fair;

        if (password.Length < 16 || entropy < 80)
            return PasswordStrength.Strong;

        return PasswordStrength.VeryStrong;
    }

    public static string GetArabicLabel(PasswordStrength strength) => strength switch
    {
        PasswordStrength.VeryWeak => "ضعيفة جداً",
        PasswordStrength.Weak => "ضعيفة",
        PasswordStrength.Fair => "متوسطة",
        PasswordStrength.Strong => "قوية",
        PasswordStrength.VeryStrong => "قوية جداً",
        _ => "غير معروفة"
    };
}
