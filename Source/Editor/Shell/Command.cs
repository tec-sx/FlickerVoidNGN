using System;
using System.Windows.Input;

namespace Straylight.Editor.Shell;

/// <summary>A button's action: a method of a view model, always able to run.</summary>
public sealed class Command : ICommand
{
    private readonly Action _run;

    public Command(Action run)
    {
        _run = run;
    }

    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter)
    {
        return true;
    }

    public void Execute(object? parameter)
    {
        _run();
    }
}
