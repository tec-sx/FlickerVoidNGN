using Straylight.Editor.Core.Setups;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Editor.Core.Tests.Setups.Timelines;
using Straylight.Editor.Core.Timelines;

namespace Straylight.Editor.Core.Tests.Setups;

/// <summary>Builds the setup editor over the Timelines view's test setup, with no level to play it on.</summary>
internal sealed class SetupEditorViewModelTestsBuilder
{
    private readonly SetupTimelinesViewModelTestsBuilder _timelines = new();

    public SetupEditorViewModel Build() => new("Animations/Humanoid.slanim", _timelines.Setup, static () => { });

    /// <summary>Selects the hand's warp to the door's handle in the Timelines view.</summary>
    public void SelectWarp(SetupEditorViewModel editor)
    {
        IEnumerable<TimelineItem> items = editor.Timelines.Timeline.Lanes.SelectMany(static lane => lane.Items);
        TimelineItem warp = items.First(item => item.Source is TimelineClipSource found && ReferenceEquals(found.Clip, _timelines.HandToHandle));
        editor.Timelines.Timeline.Select(warp);
    }
}
