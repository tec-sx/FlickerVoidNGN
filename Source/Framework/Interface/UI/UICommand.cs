using System;
using System.Windows.Input;

namespace Straylight.Framework.Interface.UI;

/// <summary>A command a view's button or key runs: a method of a view model, and whether it can run now.</summary>
public sealed class UICommand : ICommand
{
    private readonly Action _run;
    private bool _enabled = true;

    public UICommand(Action run)
    {
        _run = run;
    }

    public event EventHandler? CanExecuteChanged;

    /// <summary>Off, the command does nothing and the controls bound to it show as off.</summary>
    public bool IsEnabled
    {
        get
        {
            return _enabled;
        }
        set
        {
            if (_enabled == value)
            {
                return;
            }

            _enabled = value;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool CanExecute(object? parameter)
    {
        return _enabled;
    }

    public void Execute(object? parameter)
    {
        if (_enabled)
        {
            _run();
        }
    }
}
