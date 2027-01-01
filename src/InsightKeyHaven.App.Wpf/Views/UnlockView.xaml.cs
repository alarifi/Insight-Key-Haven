using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.App.Wpf.ViewModels;

namespace InsightKeyHaven.App.Wpf.Views;

public partial class UnlockView : UserControl
{
    public UnlockView()
    {
        InitializeComponent();
    }

    private async void Unlock_Click(object sender, RoutedEventArgs e) => await UnlockAsync();

    private async void MasterPasswordBox_KeyDown(object sender, KeyEventArgs e)
    {
        CapsLockWarning.Visibility = Keyboard.IsKeyToggled(Key.CapsLock) ? Visibility.Visible : Visibility.Collapsed;
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await UnlockAsync();
    }

    private async Task UnlockAsync()
    {
        if (DataContext is not UnlockViewModel viewModel) return;
        var password = SecurePasswordMarshaller.ToUtf8Bytes(MasterPasswordBox.SecurePassword);
        try
        {
            await viewModel.UnlockAsync(password);
            if (string.IsNullOrEmpty(viewModel.ErrorMessage)) MasterPasswordBox.Clear();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(password);
        }
    }
}
