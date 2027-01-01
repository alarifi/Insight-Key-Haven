using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml.Linq;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.App.Wpf.ViewModels;
using InsightKeyHaven.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public sealed class AppBindingRegressionTests
{
    [TestMethod]
    public void PasswordRevealUpdatesExistingWpfTextBinding() => OnSta(() =>
    {
        var account = Account();
        var text = new TextBlock { DataContext = account };
        text.SetBinding(TextBlock.TextProperty, new Binding(nameof(AppAccountRowViewModel.PasswordPlain)));
        Assert.AreEqual(string.Empty, text.Text);
        account.RevealPasswordCommand.Execute(null);
        Assert.AreEqual("synthetic-value", text.Text);
        account.HidePasswordCommand.Execute(null);
        Assert.AreEqual(string.Empty, text.Text);
    });

    [TestMethod]
    public void AuthoredAccountRowResolvesDeleteCommandAndTotpBadge() => OnSta(() =>
    {
        var account = Account();
        var now = DateTimeOffset.UtcNow;
        var record = new AppRecord("app", "Synthetic", "Example", "", "", "", "", "", "", [], false, now, now, null);
        var deleted = false;
        var app = new AppRowViewModel(record, 0, [account], null, null, deleteAccount: _ => { deleted = true; return Task.CompletedTask; });
        var control = AccountRows(app);
        var descendants = Descendants(control).ToArray();
        var deleteButton = descendants.OfType<Button>().Single(b => (string?)b.ToolTip == "حذف الحساب");
        Assert.IsNotNull(deleteButton.Command, "Delete button must resolve the AppRowViewModel command through the accounts ItemsControl.");
        deleteButton.Command.Execute(deleteButton.CommandParameter);
        Assert.IsTrue(deleted);
        Assert.AreEqual(0, app.Accounts.Count);
        var badgeText = descendants.OfType<TextBlock>().SingleOrDefault(t => t.Text == "مفعل");
        Assert.IsNotNull(badgeText, "TOTP badge must display its label instead of a Visibility enum.");
        var badge = (Border)VisualTreeHelper.GetParent(badgeText);
        Assert.IsNotNull(badge.Background);
        Assert.AreEqual(Visibility.Visible, badge.Visibility);
    });

    [TestMethod]
    public void CleanupCandidateBadgeResolvesAuthoredBinding() => OnSta(() =>
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "src", "InsightKeyHaven.App.Wpf", "Views", "VaultCleanupView.xaml"))) root = root.Parent;
        Assert.IsNotNull(root);
        var doc = XDocument.Load(Path.Combine(root.FullName, "src", "InsightKeyHaven.App.Wpf", "Views", "VaultCleanupView.xaml"));
        var textNode = doc.Descendants().Single(e => e.Name.LocalName == "TextBlock" && ((string?)e.Attribute("Text") == "{Binding StatusLabel}" || (string?)e.Attribute("Text") == "{Binding BadgeText}"));
        var bindingText = (string)textNode.Attribute("Text")!;
        var path = bindingText[9..^1];
        var model = new DuplicateCandidateViewModel(new DuplicateCandidate("candidate", "website", "Synthetic", "", "", DateTimeOffset.UtcNow, true));
        var text = new TextBlock { DataContext = model };
        text.SetBinding(TextBlock.TextProperty, new Binding(path));
        Assert.AreEqual(model.BadgeText, text.Text);
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void LicenseRevealUpdatesExistingWpfBindings(bool activation) => OnSta(() =>
    {
        var now = DateTimeOffset.UtcNow;
        var entry = new LicenseEntry("license", "app", "SYNTHETIC-SERIAL", "SYNTHETIC-ACTIVATION", "Serial", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now, null, null, "Official", now, now);
        var row = new LicenseRowViewModel(entry, null);
        if (activation) AssertRevealBinding(row, nameof(LicenseRowViewModel.ActivationCodePlain), row.RevealActivationCodeCommand, row.HideActivationCodeCommand, "SYNTHETIC-ACTIVATION");
        else AssertRevealBinding(row, nameof(LicenseRowViewModel.SerialPlain), row.RevealSerialCommand, row.HideSerialCommand, "SYNTHETIC-SERIAL");
    });

    [TestMethod]
    public void AppSecretRevealUpdatesExistingWpfBinding() => OnSta(() =>
    {
        var now = DateTimeOffset.UtcNow;
        var row = new AppSecretRowViewModel(new AppSecret("secret", "app", "Synthetic", "Token", "SYNTHETIC-SECRET", "", now, now), null);
        AssertRevealBinding(row, nameof(AppSecretRowViewModel.SecretPlain), row.RevealSecretCommand, row.HideSecretCommand, "SYNTHETIC-SECRET");
    });

    private static void AssertRevealBinding(object row, string path, System.Windows.Input.ICommand reveal, System.Windows.Input.ICommand hide, string expected)
    {
        var text = new TextBlock { DataContext = row };
        text.SetBinding(TextBlock.TextProperty, new Binding(path));
        Assert.AreEqual(string.Empty, text.Text);
        reveal.Execute(null);
        Assert.AreEqual(expected, text.Text);
        hide.Execute(null);
        Assert.AreEqual(string.Empty, text.Text);
    }

    private static ItemsControl AccountRows(AppRowViewModel app)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "src", "InsightKeyHaven.App.Wpf", "Views", "AppsView.xaml"))) root = root.Parent;
        Assert.IsNotNull(root);
        var doc = XDocument.Load(Path.Combine(root.FullName, "src", "InsightKeyHaven.App.Wpf", "Views", "AppsView.xaml"));
        XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var template = doc.Descendants(presentation + "DataTemplate").Single(e => (string?)e.Attribute("DataType") == "{x:Type vm:AppAccountRowViewModel}");
        var xaml = "<ItemsControl xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:vm=\"clr-namespace:InsightKeyHaven.App.Wpf.ViewModels;assembly=InsightKeyHaven\" xmlns:local=\"clr-namespace:InsightKeyHaven.App.Wpf.Converters;assembly=InsightKeyHaven\"><ItemsControl.Resources><BooleanToVisibilityConverter x:Key=\"BoolToVis\"/><local:InverseBoolToVisibilityConverter x:Key=\"BoolToInvVis\"/></ItemsControl.Resources><ItemsControl.ItemTemplate>" + template + "</ItemsControl.ItemTemplate></ItemsControl>";
        var control = (ItemsControl)XamlReader.Parse(xaml);
        control.DataContext = app;
        control.ItemsSource = app.Accounts;
        control.Measure(new Size(1200, 400));
        control.Arrange(new Rect(0, 0, 1200, 400));
        control.UpdateLayout();
        return control;
    }

    private static AppAccountRowViewModel Account()
    {
        var now = DateTimeOffset.UtcNow;
        return new AppAccountRowViewModel(new AppAccount("account", "app", "Synthetic", "synthetic@example.test", "synthetic", "synthetic-value", "", "", "", now, now, "SYNTHETIC"), new ClipboardService());
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void OnSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(15)), "WPF test thread timed out.");
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
    }
}
