using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>
/// A binding in the Timelines view's preview bar: the level's entity it is shown with, picked from those that fit it; a named
/// binding's is fixed, the one it names.
/// </summary>
public sealed partial class TimelinePreviewBinding(string name, string icon, IReadOnlyList<TimelineChoice> choices, TimelineChoice? chosen, bool isFixed, Action<TimelinePreviewBinding> changed)
    : ObservableObject
{
    public string Name => name;

    public string Icon => icon;

    public IReadOnlyList<TimelineChoice> Choices => choices;

    public bool IsFixed => isFixed;

    [ObservableProperty]
    public partial TimelineChoice? Chosen { get; set; } = chosen;

    partial void OnChosenChanged(TimelineChoice? value)
    {
        if (value is not null)
        {
            changed(this);
        }
    }
}
