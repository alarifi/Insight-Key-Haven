using System;
using System.Windows;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.ViewModels;

namespace InsightKeyHaven.App.Wpf.Views;

public partial class QuickLauncherWindow : Window
{
    public QuickLauncherWindow()
    {
        InitializeComponent();
    }

    public void ShowLauncher()
    {
        Show();
        Activate();
        SearchInputBox.Focus();
        SearchInputBox.SelectAll();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            if (DataContext is QuickLauncherViewModel vm)
            {
                vm.CopyAndDismissCommand.Execute(vm.SelectedItem);
                e.Handled = true;
            }
        }
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        Hide();
    }
}
