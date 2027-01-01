using System;
using System.Windows.Input;

namespace InsightKeyHaven.App.Wpf.Commands;

public sealed class RelayCommand<T>(Action<T> execute, Func<T, bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter)
    {
        if (parameter is null && typeof(T).IsValueType && Nullable.GetUnderlyingType(typeof(T)) == null) return false;
        return canExecute?.Invoke((T)parameter!) ?? true;
    }
    public void Execute(object? parameter) => execute((T)parameter!);
    public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
