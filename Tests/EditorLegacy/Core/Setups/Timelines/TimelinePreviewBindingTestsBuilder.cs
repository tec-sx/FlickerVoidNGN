using FlickerVoid.EditorLegacy.Core.Setups.Timelines;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups.Timelines;

/// <summary>A target binding of the preview bar offered the cellar door and the given number of the Coaching Inn's doors; it counts its changes.</summary>
internal sealed class TimelinePreviewBindingTestsBuilder
{
    private int _innDoors = 2;

    public int Changes { get; private set; }

    public TimelinePreviewBindingTestsBuilder WithInnDoors(int count)
    {
        _innDoors = count;
        return this;
    }

    public TimelinePreviewBinding Build()
    {
        List<TimelineChoice> choices = [TimelineChoice.Of("Cellar Door")];
        for (int door = 0; door < _innDoors; door++)
        {
            choices.Add(TimelineChoice.Of("Coaching Inn", $"storey.0.door.{door}"));
        }

        return new TimelinePreviewBinding("Door", "Target", choices, choices[0], false, _ => Changes++);
    }
}
