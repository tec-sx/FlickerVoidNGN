using FlickerVoid.EditorLegacy.Core.Setups;
using FlickerVoid.EditorLegacy.Core.Setups.Timelines;
using FlickerVoid.EditorLegacy.Core.Tests.Setups.Timelines;
using FlickerVoid.EditorLegacy.Core.Timelines;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups;

/// <summary>Builds the setup editor over the Timelines view's test setup, with no level to play it on.</summary>
internal sealed class SetupEditorViewModelTestsBuilder
{
    private readonly SetupTimelinesViewModelTestsBuilder _timelines = new();

    public SetupEditorViewModel Build() => new("Animations/Humanoid.fvanim", _timelines.Setup, static () => { });

    /// <summary>Selects the hand's warp to the door's handle in the Timelines view.</summary>
    public void SelectWarp(SetupEditorViewModel editor)
    {
        IEnumerable<TimelineItem> items = editor.Timelines.Timeline.Lanes.SelectMany(static lane => lane.Items);
        TimelineItem warp = items.First(item => item.Source is TimelineClipSource found && ReferenceEquals(found.Clip, _timelines.HandToHandle));
        editor.Timelines.Timeline.Select(warp);
    }
}
