using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Acts;

/// <summary>A version of an act by its name, and why it could not play with those on the stage.</summary>
public sealed class ActVersionRow : ObservableObject
{
    private string _lack = string.Empty;

    public ActVersionRow(string name)
    {
        Name = name;
    }

    public string Name { get; }

    /// <summary>Why it can't play as they stand; empty when it could.</summary>
    public string Lack
    {
        get { return _lack; }
        set
        {
            if (SetProperty(ref _lack, value))
            {
                OnPropertyChanged(nameof(IsLacking));
            }
        }
    }

    public bool IsLacking
    {
        get { return _lack.Length > 0; }
    }
}
