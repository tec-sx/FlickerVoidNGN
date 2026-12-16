using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Editor.Setups;

namespace Straylight.Editor.Tests.Setups;

public sealed class LayoutTimelineStandInsTests : IDisposable
{
    private readonly LayoutTimelineStandInsTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void KeepsAnEntityAndASpawnedPartInTheLayout()
    {
        LayoutTimelineStandIns standIns = _builder.Build();

        standIns.Set("Animations/Fox/Fox.slanim", "Use.Door", "Door", TimelineChoice.Of("Coaching Inn", "storey.0.door.4"));
        standIns.Set("Animations/Fox/Fox.slanim", "Use.Door", "Fox", TimelineChoice.Of("Protagonist"));

        LayoutTimelineStandIns again = _builder.Build();
        again.Get("Animations/Fox/Fox.slanim", "Use.Door", "Door").Should().Be(TimelineChoice.Of("Coaching Inn", "storey.0.door.4"));
        again.Get("Animations/Fox/Fox.slanim", "Use.Door", "Fox").Should().Be(TimelineChoice.Of("Protagonist"));
        again.Get("Animations/Fox/Fox.slanim", "Use.PickUp", "Door").Should().BeNull();
    }

    [Fact]
    public void KeepsNothingWithoutALayout()
    {
        LayoutTimelineStandIns standIns = _builder.BuildWithoutLayout();

        standIns.Set("Animations/Fox/Fox.slanim", "Use.Door", "Door", TimelineChoice.Of("Cellar Door"));

        standIns.Get("Animations/Fox/Fox.slanim", "Use.Door", "Door").Should().BeNull();
    }
}
