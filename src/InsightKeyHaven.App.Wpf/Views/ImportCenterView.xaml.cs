using System.Windows.Controls;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.ViewModels;

namespace InsightKeyHaven.App.Wpf.Views;

public partial class ImportCenterView : UserControl
{
    public ImportCenterView()
    {
        InitializeComponent();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ImportCenterViewModel vm) return;
        var view = CollectionViewSource.GetDefaultView(vm.DisplayedItems);
        if (view.GroupDescriptions.Count == 0) view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ImportItemViewModel.GroupDisplay)));
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DataContext is ImportCenterViewModel { IsImporting: false, IsLoading: false } && e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (DataContext is ImportCenterViewModel vm && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            await vm.LoadPathsAsync(paths);
    }

    private async void OnReviewClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is ImportCenterViewModel vm && sender is FrameworkElement { DataContext: ImportItemViewModel item })
            await ReviewAsync(vm, item);
    }

    private async void OnReviewSelected(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is ImportCenterViewModel vm && ImportItemsList.SelectedItem is ImportItemViewModel item)
            await ReviewAsync(vm, item);
    }

    private static async Task ReviewAsync(ImportCenterViewModel vm, ImportItemViewModel item)
    {
        try { await vm.ReviewItemAsync(item); }
        catch (Exception) { vm.ImportWarnings.Add("تعذرت إعادة فحص السجل؛ أعد تحميل الملفات قبل الحفظ."); }
    }
}
