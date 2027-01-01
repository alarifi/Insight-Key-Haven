using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.App.Wpf.ViewModels;

namespace InsightKeyHaven.App.Wpf.Views;

public partial class CreateVaultView : UserControl
{
    public CreateVaultView()
    {
        InitializeComponent();
    }

    private async void CreateVault_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not CreateVaultViewModel viewModel) return;
        var password = SecurePasswordMarshaller.ToUtf8Bytes(MasterPasswordBox.SecurePassword);
        var confirmation = SecurePasswordMarshaller.ToUtf8Bytes(ConfirmPasswordBox.SecurePassword);
        try
        {
            await viewModel.CreateAsync(password, confirmation, MasterPasswordBox.SecurePassword.Length, ConfirmPasswordBox.SecurePassword.Length);
            if (string.IsNullOrEmpty(viewModel.ErrorMessage))
            {
                MasterPasswordBox.Clear();
                ConfirmPasswordBox.Clear();
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(password);
            CryptographicOperations.ZeroMemory(confirmation);
        }
    }
}
