using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EditorLegacy.Core.Undo;
using FlickerVoid.EngineLegacy.Audio.Music;

using NSubstitute;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

/// <summary>
/// Builds the edits of an arrangement laid out by <see cref="ArrangementTimelineTestsBuilder"/>, with an undo history that each
/// edit records a step in, and prompts the test answers.
/// </summary>
internal sealed class ArrangementEditsTestsBuilder
{
    public ArrangementTimelineTestsBuilder Arrangement { get; } = new();

    public UndoHistory History { get; } = new();

    public IArrangementPrompts Prompts { get; } = Substitute.For<IArrangementPrompts>();

    public int Edits { get; private set; }

    public ArrangementTimeline Timeline { get; private set; } = null!;

    public ArrangementEdits Build()
    {
        Timeline = Arrangement.Build();
        ArrangementEdits edits = new(Timeline, Edited, History, Prompts);
        Timeline.Timeline.Editor = edits;
        return edits;
    }

    public TimelineItem ItemOf(object source)
    {
        return Timeline.Timeline.GetRows().SelectMany(row => row.Lane.Items).First(item => Equals(item.Source, source) || (item.Source is ClipPass pass && ReferenceEquals(pass.Clip, source)));
    }

    public TimelineRegion RegionOf(MusicCue cue) => Timeline.Timeline.Regions.First(region => ReferenceEquals(region.Source, cue));

    /// <summary>The undo steps recorded, counted by undoing them all.</summary>
    public int CountSteps()
    {
        int steps = 0;
        while (History.Undo())
        {
            steps++;
        }

        return steps;
    }

    private void Edited()
    {
        Edits++;
        History.Record(new MarkStep());
    }

    private sealed class MarkStep() : UndoStep("Edit")
    {
        public override void Undo()
        {
        }

        public override void Redo()
        {
        }
    }
}
