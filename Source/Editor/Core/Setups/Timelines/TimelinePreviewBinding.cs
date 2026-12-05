using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>A binding in the Timelines view's preview bar: the level's entity it is shown with, picked from those that fit it.</summary>
public sealed partial class TimelinePreviewBinding(string name, string icon, IReadOnlyList<string> choices, string chosen, Action<TimelinePreviewBinding> changed)
    : ObservableObject
{
    public string Name => name;

    public string Icon => icon;

    public IReadOnlyList<string> Choices => choices;

    [ObservableProperty]
    public partial string Chosen { get; set; } = chosen;

    partial void OnChosenChanged(string value) => changed(this);
}
