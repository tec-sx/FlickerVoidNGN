using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Rules;
using Straylight.Editor.Core.Setups.Files;

namespace Straylight.Editor.Core.Tests.Setups.Timelines;

/// <summary>
/// Builds the Timelines view of a humanoid setup as board 12 draws it, counting the edits it reports: Use.Door (the actor reaches
/// for the handle and opens the door, warped to the use point and then the hand to the handle, looking at it and reaching for it,
/// with its sounds and the use, as the door swings in its own Swing scope), four more Use timelines and two held Sit ones; the
/// stand-ins it previews with are kept in <see cref="StandIns"/>.
/// </summary>
internal sealed class SetupTimelinesViewModelTestsBuilder
{
    public PoseGraphFile Setup { get; } = CreateSetup();

    public const string Path = "Animations/Humanoid/Humanoid.slanim";

    public FakeTimelinePreview Preview { get; } = new();

    public FakeTimelineStandIns StandIns { get; } = new();

    public int Edits { get; private set; }

    public SetupTimelinesViewModel Build()
    {
        SetupTypes types = SetupTestTypes.Create();
        return new SetupTimelinesViewModel(Path, Setup, () => Edits++, types, preview: Preview, standIns: StandIns);
    }

    /// <summary>The setup reaches with the limb by a limbIk node.</summary>
    public SetupTimelinesViewModelTestsBuilder WithLimbIk(string limb)
    {
        Setup.Nodes.Add(new LimbIkNode { Id = $"reach {limb}", Limb = limb });
        return this;
    }

    public TimelineFile Door => Setup.Timelines["Use.Door"];

    public WarpClip HandToHandle => (WarpClip)Door.Lanes[1].Clips[1];

    private static PoseGraphFile CreateSetup()
    {
        PoseGraphFile setup = new() { Skeleton = "Skeletons/Humanoid.slskeleton", Scopes = ["FullBody", "UpperBody"] };
        setup.Timelines["Use.Door"] = CreateDoor();
        setup.Timelines["Use.Door_OneHand"] = CreateShort(2.55f);
        setup.Timelines["Use.Lever"] = CreateShort(1.9f);
        setup.Timelines["Use.PickUp"] = CreateShort(1.2f);
        setup.Timelines["Use.Drink"] = CreateShort(3.1f);
        TimelineFile chair = CreateShort(1.5f);
        chair.AtEnd = TimelineEnd.Hold;
        setup.Timelines["Sit.Chair"] = chair;
        TimelineFile bench = CreateShort(1.5f);
        bench.AtEnd = TimelineEnd.Hold;
        setup.Timelines["Sit.Bench"] = bench;
        return setup;
    }

    private static TimelineFile CreateDoor()
    {
        TimelineFile door = new() { Motion = SetupTags.Get("Use.Door"), CutUntil = "Interact.Use" };
        door.Bindings.Add(new TimelineBinding { Name = "Actor", Source = TimelineBindingSource.Player });
        door.Bindings.Add(new TimelineBinding { Name = "Door", Source = TimelineBindingSource.Target });
        TimelineLane body = new() { Binding = "Actor", Kind = TimelineLaneKind.Play, Scope = "FullBody" };
        body.Clips.Add(new PlayClip { Plays = "Animations/Humanoid/Reach_Door.slclip", Start = 0, Length = 0.9f });
        body.Clips.Add(new PlayClip { Plays = "Animations/Humanoid/OpenDoor.slclip", Start = 0.6f, Length = 1.8f });
        TimelineLane warp = new() { Binding = "Actor", Kind = TimelineLaneKind.Warp };
        warp.Clips.Add(new WarpClip { Start = 0, Length = 0.5f, Target = new TimelinePlace { Binding = "Door", Place = TimelinePlace.Reach } });
        warp.Clips.Add(new WarpClip { Joint = "Hand.Right", Start = 0.7f, Length = 0.6f, BlendIn = 0.1f, BlendOut = 0.15f, Target = new TimelinePlace { Binding = "Door", Place = "Handle" } });
        TimelineLane look = new() { Binding = "Actor", Kind = TimelineLaneKind.Look };
        look.Clips.Add(new LookClip { Start = 0.2f, Length = 1.4f, Target = new TimelinePlace { Binding = "Door", Place = "Handle" } });
        TimelineLane reach = new() { Binding = "Actor", Kind = TimelineLaneKind.Reach };
        reach.Clips.Add(new ReachClip { Limb = "Arm.Right", Start = 0.7f, Length = 0.8f, Target = new TimelinePlace { Binding = "Door", Place = "Handle" } });
        TimelineLane events = new() { Binding = "Actor", Kind = TimelineLaneKind.Events };
        events.Events.Add(new TimelineEvent { Name = "Sound.Door.Handle", Time = 0.9f });
        events.Events.Add(new TimelineEvent { Name = "Interact.Use", Time = 1.3f });
        TimelineLane swing = new() { Binding = "Door", Kind = TimelineLaneKind.Play, Scope = "Swing" };
        swing.Clips.Add(new PlayClip { Plays = "Animations/Doors/Door_Swing.slclip", Start = 1.3f, Length = 1.1f });
        TimelineLane opened = new() { Binding = "Door", Kind = TimelineLaneKind.Events };
        opened.Events.Add(new TimelineEvent { Name = "Door.Opened", Time = 2.2f });
        door.Lanes.AddRange([body, warp, look, reach, events, swing, opened]);
        return door;
    }

    private static TimelineFile CreateShort(float length)
    {
        TimelineFile timeline = new();
        timeline.Bindings.Add(new TimelineBinding { Name = "Actor", Source = TimelineBindingSource.Player });
        TimelineLane body = new() { Binding = "Actor", Kind = TimelineLaneKind.Play, Scope = "FullBody" };
        body.Clips.Add(new PlayClip { Plays = "Animations/Humanoid/Use.slclip", Length = length });
        timeline.Lanes.Add(body);
        return timeline;
    }
}
