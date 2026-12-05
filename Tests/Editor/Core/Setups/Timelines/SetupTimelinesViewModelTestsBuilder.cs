using FlickerVoid.Editor.Core.Setups.Timelines;
using FlickerVoid.Engine.Animation;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Timelines;
using FlickerVoid.Engine.Gameplay.Tags;
using FlickerVoid.Engine.Runtime.Data;

namespace FlickerVoid.Editor.Core.Tests.Setups.Timelines;

/// <summary>
/// Builds the Timelines view of a humanoid setup as board 12 draws it, counting the edits it reports: Use.Door (the actor reaches
/// for the handle and opens the door, warped to the use point and then the hand to the handle, looking at it and reaching for it,
/// with its sounds and the use, as the door swings), four more Use timelines and two held Sit ones.
/// </summary>
internal sealed class SetupTimelinesViewModelTestsBuilder
{
    public PoseGraphFile Setup { get; } = CreateSetup();

    public FakeTimelinePreview Preview { get; } = new();

    public int Edits { get; private set; }

    public SetupTimelinesViewModel Build()
    {
        DataTypes types = new();
        types.AddPoseGraphTypes();
        return new SetupTimelinesViewModel("Animations/Humanoid/Humanoid.fvanim", Setup, () => Edits++, types, preview: Preview);
    }

    public TimelineFile Door => Setup.Timelines["Use.Door"];

    public WarpClip HandToHandle => (WarpClip)Door.Lanes[1].Clips[1];

    private static PoseGraphFile CreateSetup()
    {
        PoseGraphFile setup = new() { Skeleton = "Skeletons/Humanoid.fvskeleton", Scopes = ["FullBody", "UpperBody"] };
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
        TimelineFile door = new() { Motion = new Tag("Use.Door"), CutUntil = "Interact.Use" };
        door.Bindings.Add(new TimelineBinding { Name = "Actor", Source = TimelineBindingSource.Player });
        door.Bindings.Add(new TimelineBinding { Name = "Door", Source = TimelineBindingSource.Target });
        TimelineLane body = new() { Binding = "Actor", Kind = TimelineLaneKind.Play, Scope = "FullBody" };
        body.Clips.Add(new PlayClip { Plays = "Animations/Humanoid/Reach_Door.fvclip", Start = 0, Length = 0.9f });
        body.Clips.Add(new PlayClip { Plays = "Animations/Humanoid/OpenDoor.fvclip", Start = 0.6f, Length = 1.8f });
        TimelineLane warp = new() { Binding = "Actor", Kind = TimelineLaneKind.Warp };
        warp.Clips.Add(new WarpClip { Start = 0, Length = 0.5f, Target = new TimelinePlace { Binding = "Door", Place = TimelinePlace.UsePoint } });
        warp.Clips.Add(new WarpClip { Joint = "Hand.Right", Start = 0.7f, Length = 0.6f, BlendIn = 0.1f, BlendOut = 0.15f, Target = new TimelinePlace { Binding = "Door", Place = "Handle" } });
        TimelineLane look = new() { Binding = "Actor", Kind = TimelineLaneKind.Look };
        look.Clips.Add(new LookClip { Start = 0.2f, Length = 1.4f, Target = new TimelinePlace { Binding = "Door", Place = "Handle" } });
        TimelineLane reach = new() { Binding = "Actor", Kind = TimelineLaneKind.Reach };
        reach.Clips.Add(new ReachClip { Limb = "Arm.Right", Start = 0.7f, Length = 0.8f, Target = new TimelinePlace { Binding = "Door", Place = "Handle" } });
        TimelineLane events = new() { Binding = "Actor", Kind = TimelineLaneKind.Events };
        events.Events.Add(new TimelineEvent { Name = "Sound.Door.Handle", Time = 0.9f });
        events.Events.Add(new TimelineEvent { Name = "Interact.Use", Time = 1.3f });
        TimelineLane swing = new() { Binding = "Door", Kind = TimelineLaneKind.Play };
        swing.Clips.Add(new PlayClip { Plays = "Animations/Doors/Door_Swing.fvclip", Start = 1.3f, Length = 1.1f });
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
        body.Clips.Add(new PlayClip { Plays = "Animations/Humanoid/Use.fvclip", Length = length });
        timeline.Lanes.Add(body);
        return timeline;
    }
}
