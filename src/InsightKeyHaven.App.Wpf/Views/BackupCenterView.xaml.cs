using System.Windows;
using System.Windows.Controls;
using InsightKeyHaven.App.Wpf.ViewModels;

namespace InsightKeyHaven.App.Wpf.Views;

public partial class BackupCenterView : UserControl
{
    public BackupCenterView()
    {
        InitializeComponent();
    }

    private void OnBackupPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is BackupCenterViewModel vm && sender is PasswordBox pb)
        {
            vm.BackupPassword = pb.Password;
        }
    }

    private void OnBackupPasswordConfirmChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is BackupCenterViewModel vm && sender is PasswordBox pb)
        {
            vm.BackupPasswordConfirm = pb.Password;
        }
    }

    private void OnRestorePasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is BackupCenterViewModel vm && sender is PasswordBox pb)
        {
            vm.RestorePassword = pb.Password;
        }
    }
}
