using System.IO;
using System.Security.Cryptography;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public sealed class CreateVaultViewModel : ViewModelBase
{
    private readonly Func<byte[], CancellationToken, Task> _createVault;
    private bool _isBusy;
    private string _errorMessage = string.Empty;

    public CreateVaultViewModel(Func<byte[], CancellationToken, Task> createVault)
    {
        _createVault = createVault;
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public async Task CreateAsync(byte[] password, byte[] confirmation, int passwordCharacterCount, int confirmationCharacterCount, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(confirmation);
        ErrorMessage = string.Empty;

        if (passwordCharacterCount < 12 || confirmationCharacterCount < 12)
        {
            ErrorMessage = "استخدم كلمة مرور رئيسية أطول (12 محرفًا على الأقل).";
            return;
        }

        if (!CryptographicOperations.FixedTimeEquals(password, confirmation))
        {
            ErrorMessage = "كلمتا المرور غير متطابقتين.";
            return;
        }

        IsBusy = true;
        try
        {
            await _createVault(password, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "تم إلغاء إنشاء الخزنة.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or System.Security.Cryptography.CryptographicException)
        {
            ErrorMessage = "تعذر إنشاء الخزنة. تحقق من صلاحيات المجلد وحاول مرة أخرى.";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
