using System.IO;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed class AppPaths
{
    public AppPaths() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InsightKeyHaven"))
    {
    }

    public AppPaths(string baseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);
        RootDirectory = baseDirectory;
        VaultDirectory = Path.Combine(RootDirectory, "vault");
        DatabasePath = Path.Combine(VaultDirectory, "vault.db");
        MetadataPath = Path.Combine(VaultDirectory, "vault.meta.json");
        AttachmentsDirectory = Path.Combine(VaultDirectory, "attachments");
        IconsDirectory = Path.Combine(VaultDirectory, "icons");
        BackupDirectory = Path.Combine(RootDirectory, "backups");
        ConfigurationDirectory = Path.Combine(RootDirectory, "config");
    }

    public string RootDirectory { get; }
    public string VaultDirectory { get; }
    public string DatabasePath { get; }
    public string MetadataPath { get; }
    public string AttachmentsDirectory { get; }
    public string IconsDirectory { get; }
    public string BackupDirectory { get; }
    public string ConfigurationDirectory { get; }

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(VaultDirectory);
        Directory.CreateDirectory(AttachmentsDirectory);
        Directory.CreateDirectory(IconsDirectory);
        Directory.CreateDirectory(BackupDirectory);
        Directory.CreateDirectory(ConfigurationDirectory);
    }
}
