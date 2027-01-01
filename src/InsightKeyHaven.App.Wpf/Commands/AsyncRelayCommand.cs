using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace InsightKeyHaven.App.Wpf.Commands;

public class AsyncRelayCommand : ICommand, INotifyPropertyChanged, IDisposable
{
    private readonly Func<CancellationToken, Task> _execute;
    private readonly Func<bool>? _canExecute;
    private bool _isExecuting;
    private CancellationTokenSource? _cts;
    private EventHandler? _canExecuteChanged;
    public event EventHandler? CanExecuteChanged
    {
        add
        {
            CommandManager.RequerySuggested += value;
            _canExecuteChanged += value;
        }
        remove
        {
            CommandManager.RequerySuggested -= value;
            _canExecuteChanged -= value;
        }
    }
    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsExecuting
    {
        get => _isExecuting;
        private set
        {
            if (_isExecuting != value)
            {
                _isExecuting = value;
                OnPropertyChanged();
                NotifyCanExecuteChanged();
            }
        }
    }

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute)
    {
    }

    public AsyncRelayCommand(Func<CancellationToken, Task> execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => !IsExecuting && (_canExecute?.Invoke() ?? true);

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter)) return;

        IsExecuting = true;
        _cts = new CancellationTokenSource();

        try
        {
            await _execute(_cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Canceled
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Async command error: {ex}");
        }
        finally
        {
            IsExecuting = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    public void Cancel()
    {
        if (IsExecuting)
        {
            _cts?.Cancel();
        }
    }

    public void NotifyCanExecuteChanged()
    {
        _canExecuteChanged?.Invoke(this, EventArgs.Empty);
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(CommandManager.InvalidateRequerySuggested);
        }
        else
        {
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public void Dispose()
    {
        _cts?.Dispose();
        _cts = null;
        GC.SuppressFinalize(this);
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public class AsyncRelayCommand<T> : ICommand, INotifyPropertyChanged, IDisposable
{
    private readonly Func<T, CancellationToken, Task> _execute;
    private readonly Func<T, bool>? _canExecute;
    private bool _isExecuting;
    private CancellationTokenSource? _cts;
    private EventHandler? _canExecuteChanged;
    public event EventHandler? CanExecuteChanged
    {
        add
        {
            CommandManager.RequerySuggested += value;
            _canExecuteChanged += value;
        }
        remove
        {
            CommandManager.RequerySuggested -= value;
            _canExecuteChanged -= value;
        }
    }
    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsExecuting
    {
        get => _isExecuting;
        private set
        {
            if (_isExecuting != value)
            {
                _isExecuting = value;
                OnPropertyChanged();
                NotifyCanExecuteChanged();
            }
        }
    }

    public AsyncRelayCommand(Func<T, Task> execute, Func<T, bool>? canExecute = null)
        : this((param, _) => execute(param), canExecute)
    {
    }

    public AsyncRelayCommand(Func<T, CancellationToken, Task> execute, Func<T, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter)
    {
        if (IsExecuting) return false;
        if (parameter is null && typeof(T).IsValueType && Nullable.GetUnderlyingType(typeof(T)) == null) return false;
        return _canExecute?.Invoke((T)parameter!) ?? true;
    }

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter)) return;

        IsExecuting = true;
        _cts = new CancellationTokenSource();

        try
        {
            await _execute((T)parameter!, _cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Canceled
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Async command error: {ex}");
        }
        finally
        {
            IsExecuting = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    public void Cancel()
    {
        if (IsExecuting)
        {
            _cts?.Cancel();
        }
    }

    public void NotifyCanExecuteChanged()
    {
        _canExecuteChanged?.Invoke(this, EventArgs.Empty);
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(CommandManager.InvalidateRequerySuggested);
        }
        else
        {
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public void Dispose()
    {
        _cts?.Dispose();
        _cts = null;
        GC.SuppressFinalize(this);
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
