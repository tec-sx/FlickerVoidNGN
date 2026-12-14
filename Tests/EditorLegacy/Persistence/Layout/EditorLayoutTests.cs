using FlickerVoid.EditorLegacy.Persistence.Layout;

namespace FlickerVoid.EditorLegacy.Persistence.Tests.Layout;

public sealed class EditorLayoutTests : IDisposable
{
    private readonly EditorLayoutTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void StartsWithTheContextPanelOverTheOutliner()
    {
        EditorLayout layout = _builder.Build();

        layout.PanelsSwapped.Should().BeFalse();
    }

    [Fact]
    public void RemembersSwappedPanelsForTheNextRun()
    {
        EditorLayout layout = _builder.Build();

        layout.PanelsSwapped = true;

        _builder.Build().PanelsSwapped.Should().BeTrue();
    }

    [Fact]
    public void StartsOverWhenTheFileCantBeRead()
    {
        EditorLayout layout = _builder.WithBrokenFile().Build();

        layout.PanelsSwapped.Should().BeFalse();
    }

    [Fact]
    public void StartsWithTheDrawerClosedAndThePanelsAtTheirDesignedSizes()
    {
        EditorLayout layout = _builder.Build();

        layout.ContentOpen.Should().BeFalse();
        layout.ContentHeight.Should().Be(318);
        layout.DayDockHeight.Should().Be(300);
        layout.SideWidth.Should().Be(320);
        layout.MusicDockHeight.Should().Be(236);
    }

    [Fact]
    public void RemembersTheDrawerAndThePanelSizesForTheNextRun()
    {
        EditorLayout layout = _builder.Build();

        layout.ContentOpen = true;
        layout.ContentHeight = 420;
        layout.DayDockHeight = 260;
        layout.SideWidth = 380;
        layout.MusicDockHeight = 300;

        EditorLayout next = _builder.Build();
        next.ContentOpen.Should().BeTrue();
        next.ContentHeight.Should().Be(420);
        next.DayDockHeight.Should().Be(260);
        next.SideWidth.Should().Be(380);
        next.MusicDockHeight.Should().Be(300);
    }

    [Fact]
    public void KeepsTheAudioBufferChosenAndStartsAt1024Frames()
    {
        EditorLayout layout = _builder.Build();
        layout.AudioBufferFrames.Should().Be(1024);

        layout.AudioBufferFrames = 4096;

        EditorLayout next = _builder.Build();
        next.AudioBufferFrames.Should().Be(4096);
    }

    [Fact]
    public void NeverBringsAPanelBackTooSmallToGrab()
    {
        EditorLayout layout = _builder.Build();

        layout.ContentHeight = 4;
        layout.SideWidth = 0;
        layout.MusicDockHeight = 10;

        EditorLayout next = _builder.Build();
        next.ContentHeight.Should().Be(EditorLayout.MinimumSize);
        next.SideWidth.Should().Be(EditorLayout.MinimumSize);
        next.MusicDockHeight.Should().Be(EditorLayout.MinimumSize);
    }

    [Fact]
    public void KeepsTimelineStandIns()
    {
        EditorLayout layout = _builder.Build();

        layout.SetStandIn("Fox.fvanim", "Use.Door", "Door", new TimelineStandIn { Entity = "Coaching Inn", Part = "storey.0.door.4" });
        layout.SetStandIn("Fox.fvanim", "Use.PickUp", "Item", new TimelineStandIn { Entity = "Cellar Key" });

        EditorLayout next = _builder.Build();
        next.GetStandIn("Fox.fvanim", "Use.Door", "Door").Should().BeEquivalentTo(new TimelineStandIn { Entity = "Coaching Inn", Part = "storey.0.door.4" });
        next.GetStandIn("Fox.fvanim", "Use.PickUp", "Item")!.Entity.Should().Be("Cellar Key");
        next.GetStandIn("Fox.fvanim", "Use.PickUp", "Door").Should().BeNull();
        next.GetStandIn("Innkeeper.fvanim", "Use.Door", "Door").Should().BeNull();
    }
}
