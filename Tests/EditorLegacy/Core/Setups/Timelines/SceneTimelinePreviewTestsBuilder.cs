using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Buildings;
using FlickerVoid.EditorLegacy.Core.Setups.Timelines;
using FlickerVoid.EditorLegacy.Core.Tests.Scenes;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Buildings;
using FlickerVoid.EngineLegacy.Buildings.Serialization;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups.Timelines;

/// <summary>
/// Builds the Timelines view's preview over a level, with interaction as a game adds it. The Slider (<see cref="EditorSceneTestsBuilder.Slider"/>)
/// stands at the origin playing the Slider setup: one Body scope, and a Slide timeline whose Actor (its player) plays the model's
/// Slide take into it for a second; Slide.Marked does the same and sets the fact Door.Opened at 0.3 s. The Reacher
/// (<see cref="EditorSceneTestsBuilder.Reacher"/>) stands at (10, 0, -3) facing +Z, on the Reacher setup, whose limbIk node reaches
/// with its arm; three metres before it is the Door, a two-sided door whose leaf sweeps away from it, with a Bell 2.6 m up on a wall
/// two metres along X and a Key on the floor two metres back. Its timelines: Use.Door (a target accepting doors, a stance at its
/// reach with the arm, a reach and the Use event at 0.5 s), Use.Any (any target, the same stance), Use.Free (any target, no stance)
/// and Use.Keeper (a Keeper binding naming the Slider, looked at).
/// </summary>
internal sealed class SceneTimelinePreviewTestsBuilder : IDisposable
{
    public const string Setup = "Slider.fvanim";

    public const string Timeline = "Slide";

    public const string Marked = "Slide.Marked";

    public const string Reaching = "Reacher.fvanim";

    public const string UseDoor = "Use.Door";

    public const string UseAny = "Use.Any";

    public const string UseFree = "Use.Free";

    public const string UseKeeper = "Use.Keeper";

    public static readonly Tag Opened = new("Door.Opened");

    private const string Inn = "Buildings/Inn.fvbuilding";

    private static readonly Vector3 ReacherPlace = new(10, 0, -3);

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder([new TestInteractionModule()]).WithSlider().WithReacher();
    private readonly List<string> _entities =
    [
        """{ "name": "Slider", "components": { "transform": {}, "meshRenderer": { "mesh": "Slider.glb" }, "animator": { "setup": "Slider.fvanim" } } }""",
        """{ "name": "Reacher", "components": { "transform": { "position": [10, 0, -3] }, "meshRenderer": { "mesh": "Reacher.glb" }, "animator": { "setup": "Reacher.fvanim", "character": "Reacher.fvcharacter" } } }""",
        """
        { "name": "Door", "components": { "transform": { "position": [10, 0, 0] },
          "usePoint": { "offset": [0.7, 1, 0], "face": [0, 0, -1], "twoSided": true, "span": 0.8, "kind": "Interactable.Door" },
          "useSweep": { "pivot": [0, 0, 0], "radius": 0.9 } } }
        """,
        """{ "name": "Bell", "components": { "transform": { "position": [12, 0, 0] }, "usePoint": { "offset": [0, 2.6, 0], "face": [0, 0, -1], "kind": "Interactable.Button" } } }""",
        """{ "name": "Key", "components": { "transform": { "position": [10, 0, -5] }, "usePoint": { "offset": [0, 0.05, 0], "kind": "Interactable.Pickup" }, "greybox": { "size": [0.1, 0.02, 0.05] } } }""",
    ];

    private SceneTimelinePreview? _preview;

    public PoseGraphFile File { get; } = CreateSlider();

    public PoseGraphFile Reacher { get; } = CreateReacher();

    public SceneTimelinePreview Preview => _preview ??= Build();

    public World Level => _scene.Scene.Game.World;

    public AnimationSystem LevelAnimation => _scene.Scene.Game.Services.GetService<AnimationSystem>()!;

    /// <summary>The Coaching Inn, a new building (a room with a front door) with an elevator, placed ten metres along -Z.</summary>
    public SceneTimelinePreviewTestsBuilder WithInn()
    {
        BuildingFile inn = BuildingFile.Create();
        BuildingTools.SetStoreys(inn, 2, false);
        BuildingTools.AddElevator(inn, new Vector2(2, 2), 0);
        BuildingTools.Rebuild(inn);
        string json = JsonSerializer.Serialize(inn, BuildingsJsonContext.Default.BuildingFile);
        _scene.WithFile(Inn, json);
        _entities.Add($$"""{ "name": "Coaching Inn", "components": { "transform": { "position": [0, 0, -10] }, "building": { "file": "{{Inn}}" } } }""");
        return this;
    }

    /// <summary>The preview's shot of the Slide timeline at the time, the Slider bound as its Actor.</summary>
    public TimelineShot? Show(float time, string timeline = Timeline)
    {
        Dictionary<string, TimelineChoice> entities = new(StringComparer.Ordinal) { ["Actor"] = new TimelineChoice("Slider", "Slider", "") };
        TimelinePreviewRequest request = new(Setup, File, 0, timeline, entities, time, null, false);
        return Preview.Show(request);
    }

    /// <summary>The preview's shot of the Reacher's timeline at the time, toward the target, from the other side of it when asked.</summary>
    public TimelineShot? ShowUse(string timeline, TimelineChoice target, float time, bool otherSide = false)
    {
        string binding = Reacher.Timelines[timeline].Bindings[1].Name;
        Dictionary<string, TimelineChoice> entities = new(StringComparer.Ordinal)
        {
            ["Reacher"] = new TimelineChoice("Reacher", "Reacher", ""),
            [binding] = target,
        };

        TimelinePreviewRequest request = new(Reaching, Reacher, 0, timeline, entities, time, null, false) { OtherSide = otherSide };
        return Preview.Show(request);
    }

    /// <summary>The preview's shot of the Reacher's timeline at the time, no binding but its player given a stand-in.</summary>
    public TimelineShot? ShowAlone(string timeline, float time)
    {
        Dictionary<string, TimelineChoice> entities = new(StringComparer.Ordinal) { ["Reacher"] = new TimelineChoice("Reacher", "Reacher", "") };
        TimelinePreviewRequest request = new(Reaching, Reacher, 0, timeline, entities, time, null, false);
        return Preview.Show(request);
    }

    /// <summary>The level's entity of the name, or the part of the placed entity of the name.</summary>
    public Entity Find(TimelineChoice choice)
    {
        Entity found = _scene.Scene.Find(choice.Entity)!.Value;
        if (choice.Part.Length == 0)
        {
            return found;
        }

        EngineLegacy.Creations.CreationParts parts = _scene.Scene.Game.Services.GetService<EngineLegacy.Creations.CreationParts>()!;
        return parts.Find(found, choice.Part);
    }

    /// <summary>Where the game stands the Reacher to play the timeline toward the target, coming from where it stands in the level.</summary>
    public Stance FindStance(string timeline, TimelineChoice target, Vector3? from = null)
    {
        AnimationSystem animation = _scene.Scene.Game.Services.GetService<AnimationSystem>()!;
        Entity reacher = _scene.Scene.Find("Reacher")!.Value;
        Entity found = Find(target);
        animation.TryFindStance(reacher, timeline, found, from ?? ReacherPlace, out Stance stance).Should().BeTrue();
        return stance;
    }

    /// <summary>Where the level's Door is reached from the side that point is on, as the game finds it for a user there.</summary>
    public Vector3 FindUsePoint(TimelineChoice target)
    {
        Entity found = Find(target);
        return EngineLegacy.Interaction.Interactors.InteractionSystem.GetUsePoint(Level, found);
    }

    public void Dispose()
    {
        _preview?.Dispose();
        _scene.Dispose();
    }

    private SceneTimelinePreview Build()
    {
        JsonTypeInfo setup = _scene.Scene.Game.Data.Options.GetTypeInfo(typeof(PoseGraphFile));
        string slider = JsonSerializer.Serialize(File, setup);
        string reacher = JsonSerializer.Serialize(Reacher, setup);
        string level = $$"""{ "entities": [ {{string.Join(", ", _entities)}} ] }""";
        _scene.WithFile(Setup, slider).WithFile(Reaching, reacher).WithScene("Level.fvscene", level).Open("Level.fvscene");
        _scene.Scene.Animate(0);
        return new SceneTimelinePreview(_scene.Scene);
    }

    private static PoseGraphFile CreateSlider()
    {
        PoseGraphFile file = new() { Scopes = ["Body"] };
        file.Nodes.Add(new ScopeNode { Id = "body", Scope = "Body" });
        file.Nodes.Add(new OutputNode { Id = "output" });
        file.Links.Add(new GraphLink { From = "body", To = "output", Input = "Pose" });
        file.Timelines[Timeline] = CreateSlide();
        TimelineFile marked = CreateSlide();
        TimelineLane events = new() { Binding = "Actor", Kind = TimelineLaneKind.Events };
        events.Events.Add(new TimelineEvent { Name = "Opened", Time = 0.3f, Effects = [new FactEffect { Fact = Opened }] });
        marked.Lanes.Add(events);
        file.Timelines[Marked] = marked;
        return file;
    }

    private static TimelineFile CreateSlide()
    {
        TimelineFile timeline = new();
        timeline.Bindings.Add(new TimelineBinding { Name = "Actor", Source = TimelineBindingSource.Player });
        TimelineLane lane = new() { Binding = "Actor", Kind = TimelineLaneKind.Play, Scope = "Body" };
        lane.Clips.Add(new PlayClip { Plays = "Slider.glb#Slide", Start = 0, Length = 1 });
        timeline.Lanes.Add(lane);
        return timeline;
    }

    private static PoseGraphFile CreateReacher()
    {
        PoseGraphFile file = new() { Scopes = ["Body"] };
        file.Nodes.Add(new ScopeNode { Id = "body", Scope = "Body" });
        file.Nodes.Add(new LimbIkNode { Id = "reach", Limb = EditorSceneTestsBuilder.ReacherLimb });
        file.Nodes.Add(new OutputNode { Id = "output" });
        file.Links.Add(new GraphLink { From = "body", To = "reach", Input = "Pose" });
        file.Links.Add(new GraphLink { From = "reach", To = "output", Input = "Pose" });
        file.Timelines[UseDoor] = CreateUse("Door", new Tag("Interactable.Door"), stance: true);
        file.Timelines[UseAny] = CreateUse("Thing", Tag.None, stance: true);
        file.Timelines[UseFree] = CreateUse("Thing", Tag.None, stance: false);
        TimelineFile keeper = new();
        keeper.Bindings.Add(new TimelineBinding { Name = "Reacher", Source = TimelineBindingSource.Player });
        keeper.Bindings.Add(new TimelineBinding { Name = "Keeper", Source = TimelineBindingSource.Named, Entity = "Slider" });
        TimelineLane look = new() { Binding = "Reacher", Kind = TimelineLaneKind.Look };
        look.Clips.Add(new LookClip { Start = 0, Length = 1, Target = new TimelinePlace { Binding = "Keeper" } });
        keeper.Lanes.Add(look);
        file.Timelines[UseKeeper] = keeper;
        return file;
    }

    private static TimelineFile CreateUse(string target, Tag accepts, bool stance)
    {
        TimelineFile timeline = new();
        timeline.Bindings.Add(new TimelineBinding { Name = "Reacher", Source = TimelineBindingSource.Player });
        timeline.Bindings.Add(new TimelineBinding { Name = target, Source = TimelineBindingSource.Target, Accepts = accepts });
        if (stance)
        {
            TimelinePlace at = new() { Binding = target, Place = TimelinePlace.Reach };
            timeline.Stance = new TimelineStance { At = at, Limb = EditorSceneTestsBuilder.ReacherLimb };
        }

        TimelinePlace reach = new() { Binding = target, Place = TimelinePlace.Reach };
        TimelineLane reaching = new() { Binding = "Reacher", Kind = TimelineLaneKind.Reach };
        reaching.Clips.Add(new ReachClip { Limb = EditorSceneTestsBuilder.ReacherLimb, Start = 0, Length = 1, Target = reach });
        TimelineLane events = new() { Binding = "Reacher", Kind = TimelineLaneKind.Events };
        events.Events.Add(new TimelineEvent { Name = EngineLegacy.Animation.Timelines.Timeline.UseEvent, Time = 0.5f });
        timeline.Lanes.AddRange([reaching, events]);
        return timeline;
    }
}
