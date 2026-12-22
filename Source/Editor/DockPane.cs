using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor;

/// <summary>A dock's allocated space, separate from the size requested by its grip.</summary>
public sealed partial class DockPane : ObservableObject
{
    internal DockPane(string name)
    {
        Name = name;
    }

    public string Name { get; }

    internal double PreferredHeight { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    public partial double Height { get; internal set; }

    public bool IsShown
    {
        get { return Height > 0; }
    }
}
