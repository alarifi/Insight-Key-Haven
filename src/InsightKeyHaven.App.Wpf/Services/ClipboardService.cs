using System;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace InsightKeyHaven.App.Wpf.Services;

public class ClipboardService
{
    private DispatcherTimer? _countdownTimer;
    private string? _lastCopiedHash;

    public int ClearAfterSeconds { get; set; } = 30;

    public event Action<string, int>? Copied;
    public event Action<int>? CountdownTick;
    public event Action? Cleared;

    public void CopySecure(string value, int clearAfterSeconds = 30, string label = "البيانات السرية")
    {
        Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            try
            {
                Clipboard.SetText(value);
                _lastCopiedHash = ComputeHash(value);

                _countdownTimer?.Stop();

                var remaining = Math.Clamp(ClearAfterSeconds, 1, 3600);
                Copied?.Invoke(label, remaining);

                _countdownTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(1)
                };
                _countdownTimer.Tick += (s, e) =>
                {
                    remaining--;
                    CountdownTick?.Invoke(remaining);
                    if (remaining <= 0)
                    {
                        _countdownTimer.Stop();
                        ClearIfOwned();
                    }
                };
                _countdownTimer.Start();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Clipboard set error: {ex}");
            }
        });
    }

    public void ClearIfOwned()
    {
        Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            try
            {
                _countdownTimer?.Stop();
                if (Clipboard.ContainsText())
                {
                    var currentText = Clipboard.GetText();
                    var currentHash = ComputeHash(currentText);
                    if (currentHash == _lastCopiedHash)
                    {
                        Clipboard.Clear();
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Clipboard clear error: {ex}");
            }
            finally
            {
                _lastCopiedHash = null;
                Cleared?.Invoke();
            }
        });
    }

    private static string ComputeHash(string input)
    {
        var bytes = Encoding.UTF8.GetBytes(input);
        var hashBytes = SHA256.HashData(bytes);
        return Convert.ToBase64String(hashBytes);
    }
}
