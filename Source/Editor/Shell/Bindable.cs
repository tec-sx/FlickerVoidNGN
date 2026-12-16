using System.ComponentModel;

namespace Straylight.Editor.Shell;

/// <summary>A view model the views bind to: tells them when one of its properties changes.</summary>
public abstract class Bindable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Raise(string property)
    {
        PropertyChangedEventHandler? handler = PropertyChanged;
        if (handler is not null)
        {
            handler(this, new PropertyChangedEventArgs(property));
        }
    }
}
