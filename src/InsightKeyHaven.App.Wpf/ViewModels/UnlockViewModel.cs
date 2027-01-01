using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.Security.Vault;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public sealed class UnlockViewModel : ViewModelBase
{
    private readonly Func<byte[], CancellationToken, Task<bool>> _unlock;
    private bool _isBusy;
    private string _errorMessage = string.Empty;

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "WPF data binding requires instance property")]
    public bool IsFastUnlockAvailable => FastUnlockStorage.IsFastUnlockConfigured();
    public ICommand FastUnlockCommand { get; }

    public UnlockViewModel(Func<byte[], CancellationToken, Task<bool>> unlock)
    {
        _unlock = unlock;
        FastUnlockCommand = new AsyncRelayCommand(FastUnlockAsync, () => !IsBusy);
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

    public async Task UnlockAsync(byte[] password, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(password);
        ErrorMessage = string.Empty;
        if (password.Length == 0)
        {
            ErrorMessage = "أدخل كلمة المرور الرئيسية.";
            return;
        }

        IsBusy = true;
        try
        {
            if (!await _unlock(password, cancellationToken))
            {
                ErrorMessage = "كلمة المرور غير صحيحة أو أن بيانات الخزنة تعرضت للتلف.";
            }
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "تم إلغاء عملية الفتح.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or ArgumentException)
        {
            ErrorMessage = "تعذر قراءة الخزنة المحلية.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task FastUnlockAsync(CancellationToken cancellationToken = default)
    {
        ErrorMessage = string.Empty;
        if (!FastUnlockStorage.TryRetrieveCredential(out var pwd))
        {
            ErrorMessage = "تعذر استرجاع بيانات الفتح السريع للجهاز.";
            return;
        }

        var bytes = Encoding.UTF8.GetBytes(pwd);
        try
        {
            await UnlockAsync(bytes, cancellationToken);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }
}
