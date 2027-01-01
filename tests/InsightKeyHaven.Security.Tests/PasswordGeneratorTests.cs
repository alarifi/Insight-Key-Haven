using System;
using System.Collections.Generic;
using System.Linq;
using InsightKeyHaven.Core.Security;
using InsightKeyHaven.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.Security.Tests;

[TestClass]
public class PasswordGeneratorTests
{
    [TestMethod]
    public void GenerateWithSpecificLengthReturnsExactLength()
    {
        for (int length = 8; length <= 64; length += 8)
        {
            var options = new PasswordGeneratorOptions(Length: length);
            var password = CryptoRandomPasswordGenerator.Generate(options);
            Assert.AreEqual(length, password.Length);
        }
    }

    [TestMethod]
    public void GenerateIncludesSelectedCharacterCategories()
    {
        var options = new PasswordGeneratorOptions(
            Length: 24,
            IncludeUppercase: true,
            IncludeLowercase: true,
            IncludeNumbers: true,
            IncludeSymbols: true
        );

        var password = CryptoRandomPasswordGenerator.Generate(options);

        Assert.IsTrue(password.Any(char.IsUpper), "Must contain uppercase letter");
        Assert.IsTrue(password.Any(char.IsLower), "Must contain lowercase letter");
        Assert.IsTrue(password.Any(char.IsDigit), "Must contain digit");
        Assert.IsTrue(password.Any(c => !char.IsLetterOrDigit(c)), "Must contain symbol");
    }

    [TestMethod]
    public void ExcludeAmbiguousCharactersOmitsAmbiguousGlyphs()
    {
        var options = new PasswordGeneratorOptions(
            Length: 100,
            IncludeUppercase: true,
            IncludeLowercase: true,
            IncludeNumbers: true,
            IncludeSymbols: false,
            ExcludeAmbiguous: true
        );

        var password = CryptoRandomPasswordGenerator.Generate(options);
        char[] ambiguous = ['0', 'O', 'I', 'l', '1'];

        foreach (char a in ambiguous)
        {
            Assert.IsFalse(password.Contains(a), $"Password should not contain ambiguous char '{a}'");
        }
    }

    [TestMethod]
    public void ConsecutiveGeneratedPasswordsAreDistinct()
    {
        var options = new PasswordGeneratorOptions(Length: 20);
        var set = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < 50; i++)
        {
            var pw = CryptoRandomPasswordGenerator.Generate(options);
            Assert.IsTrue(set.Add(pw), "CSPRNG should produce unique passwords in successive calls");
        }
    }
}
