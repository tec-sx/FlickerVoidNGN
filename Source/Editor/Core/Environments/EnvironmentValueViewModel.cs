using System;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Environments;

/// <summary>
/// One value an environment can draw, as the Day dock lists it: its field at the cursor's hour, whether the environment has a
/// curve for it, and whether its curve is shown.
/// </summary>
public sealed partial class EnvironmentValueViewModel : ObservableObject
{
    public const int NoTrack = -1;

    private readonly Action<EnvironmentValueViewModel> _selected;

    public EnvironmentValueViewModel(MoodValueInfo info, FieldViewModel field, Action<EnvironmentValueViewModel> selected)
    {
        Info = info;
        Field = field;
        _selected = selected;
        Label = DisplayNames.FromIdentifier(info.Name);
    }

    public MoodValueInfo Info { get; }

    /// <summary>The value's name as files spell it, such as <c>fogColor</c>.</summary>
    public string Name
    {
        get { return Info.Name; }
    }

    public string Label { get; }

    public bool IsColor
    {
        get { return Info.IsColor; }
    }

    /// <summary>The value at the cursor's hour; editing it writes a key there.</summary>
    public FieldViewModel Field { get; }

    public NumberFieldViewModel Number
    {
        get { return (NumberFieldViewModel)Field; }
    }

    [ObservableProperty]
    public partial bool IsActive { get; internal set; }

    public int Marker
    {
        get { return TrackIndex + 1; }
    }

    /// <summary>Whether the environment has a curve for the value; without one, what lies under the environment shows.</summary>
    [ObservableProperty]
    public partial bool IsDrawn { get; set; }

    /// <summary>Whether the value's curve is shown in the curve view, or its colour in a strip.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Which of the shown curves is its own, counted from 0, so its dot takes the curve's colour; -1 while it shows none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Marker))]
    public partial int TrackIndex { get; set; } = NoTrack;

    partial void OnIsSelectedChanged(bool value)
    {
        _selected(this);
    }
}
