using System;
using System.ComponentModel;
using System.Windows.Input;

namespace Straylight.Framework.Interface.UI.Tests;

/// <summary>A view model with a title the views bind to, which tells when it changes.</summary>
public sealed class TitledModel : INotifyPropertyChanged
{
    private string _title = "The cellar key";

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Title
    {
        get
        {
            return _title;
        }

        set
        {
            _title = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
        }
    }
}

/// <summary>A view model with nothing on it.</summary>
public sealed class EmptyModel
{
}

/// <summary>A command that counts how often it ran.</summary>
public sealed class CountingCommand : ICommand
{
    public int Runs;

    public event EventHandler? CanExecuteChanged
    {
        add
        {
        }

        remove
        {
        }
    }

    public bool CanExecute(object? parameter)
    {
        return true;
    }

    public void Execute(object? parameter)
    {
        Runs++;
    }
}

/// <summary>A view model with a command a button runs.</summary>
public sealed class CommandModel
{
    public CountingCommand Press { get; } = new CountingCommand();
}
