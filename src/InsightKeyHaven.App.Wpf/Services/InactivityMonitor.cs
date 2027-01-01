using System.Windows.Input;
using System.Windows.Threading;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed class InactivityMonitor : IDisposable
{
    private TimeSpan _timeout;
    private readonly Action _onTimeout;
    private readonly DispatcherTimer _timer;
    private bool _running;

    public InactivityMonitor(TimeSpan timeout, Action onTimeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        _timeout = timeout;
        _onTimeout = onTimeout ?? throw new ArgumentNullException(nameof(onTimeout));
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _timer.Tick += OnTimerTick;
    }

    private DateTimeOffset LastActivityUtc { get; set; } = DateTimeOffset.UtcNow;

    public void UpdateTimeout(TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        _timeout = timeout;
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        LastActivityUtc = DateTimeOffset.UtcNow;
        InputManager.Current.PreProcessInput += OnPreProcessInput;
        _timer.Start();
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        InputManager.Current.PreProcessInput -= OnPreProcessInput;
        _timer.Stop();
    }

    private void OnPreProcessInput(object sender, PreProcessInputEventArgs e)
    {
        if (e.StagingItem.Input is MouseEventArgs or KeyboardEventArgs)
        {
            LastActivityUtc = DateTimeOffset.UtcNow;
        }
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (!_running || DateTimeOffset.UtcNow - LastActivityUtc < _timeout) return;
        Stop();
        _onTimeout();
    }

    public void Dispose() => Stop();
}
