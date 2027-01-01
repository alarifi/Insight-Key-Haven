using System.IO;
using InsightKeyHaven.App.Wpf.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public sealed class NativeHostPrivacyTests
{
    [TestMethod]
    public void OnlyAnExplicitRequestTypeMayLaunchTheGui()
    {
        Assert.IsTrue(NativeMessagingHostRunner.IsOpenGuiRequest("{\"type\":\"open_gui\"}"));
        Assert.IsFalse(NativeMessagingHostRunner.IsOpenGuiRequest("{\"type\":\"save_login\",\"password\":\"open_gui\"}"));
        Assert.IsFalse(NativeMessagingHostRunner.IsOpenGuiRequest("{\"type\":1}"));
        Assert.IsFalse(NativeMessagingHostRunner.IsOpenGuiRequest("[]"));
        Assert.IsFalse(NativeMessagingHostRunner.IsOpenGuiRequest("invalid"));
    }

    [TestMethod]
    public void NativeTransportHasNoPayloadFileLoggingSink()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "src", "InsightKeyHaven.App.Wpf", "Services", "NativeMessagingHostRunner.cs"))) root = root.Parent;
        Assert.IsNotNull(root, "Authored source must be available in this source checkout.");
        var source = File.ReadAllText(Path.Combine(root.FullName, "src", "InsightKeyHaven.App.Wpf", "Services", "NativeMessagingHostRunner.cs"));
        Assert.IsFalse(source.Contains("File.AppendAllText", StringComparison.Ordinal));
        Assert.IsFalse(source.Contains("Environment.CommandLine", StringComparison.Ordinal));
        Assert.IsFalse(source.Contains("native_host.log", StringComparison.Ordinal));
    }
}
