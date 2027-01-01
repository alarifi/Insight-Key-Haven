using System;
using System.IO;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Services;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public sealed class CsvImportViewModel : ImportCenterViewModel
{
    public CsvImportViewModel() : base()
    {
    }

    public CsvImportViewModel(VaultService vaultService, Action<string>? onNavigate = null)
        : base(vaultService, onNavigate)
    {
    }

    // Backward-compatibility aliases for legacy v0.4 callers and tests
    public void LoadCsvFile(string filePath)
    {
        LoadSingleFileAsync(filePath).GetAwaiter().GetResult();
    }

    public int TotalRowsCount => TotalItemsCount;
    public int ValidRowsCount => ValidItemsCount;
    public int InvalidRowsCount => TotalItemsCount - ValidItemsCount;
    public ICommand ImportCommand => ExecuteImportCommand;
}
