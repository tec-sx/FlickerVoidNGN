using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Tests.Frames;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Entities;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Logic;

/// <summary>
/// Builds an animation system playing one character of the test body whose setup is <see cref="AnimationSystemTestsBuilder.LayeredSetup"/>
/// with the parameters and machines added, by a character file naming <see cref="Map"/>, the motion map entries and transitions
/// added. Its clips: Idle, Walk and Drunk Walk loop for a second; Start, Stop and Wave play once, a third of a second, a third
/// and a second.
/// </summary>
internal sealed class CharacterLogicTestsBuilder : IDisposable
{
    public const string Machine = "Locomotion";

    public const string Upper = "Gestures";

    public const string Map = "Hero.fvmotions";

    public const string Setup = "Logic.fvanim";

    private const string CharacterPath = "Hero.fvcharacter";

    private readonly AnimationSystemTestsBuilder _system = new();
    private readonly PoseGraphFile _setup = AnimationSystemTestsBuilder.LayeredSetup();
    private readonly SetupMachine _machine = new() { Scope = "FullBody" };
    private readonly MotionMapFile _map = new();
    private readonly AnimationParameters _parameters = new();
    private readonly Animator _animator = new() { Character = CharacterPath };
    private AnimationSystem? _built;
    private Entity _hero;
    private Tag[] _granted = [];

    public CharacterLogicTestsBuilder()
    {
        _system.WithClip("Idle.fvclip", static clip => clip.WithFrames(31).WithHeld("spine", Vector3.UnitX, 0.1f));
        _system.WithClip("Walk.fvclip", static clip => clip.WithFrames(31).WithSwing("leg_l", Vector3.UnitX, 0.5f, 1));
        _system.WithClip("Drunk Walk.fvclip", static clip => clip.WithFrames(31).WithSwing("leg_l", Vector3.UnitX, 0.8f, 1));
        _system.WithClip("Start.fvclip", static clip => clip.WithFrames(11).WithHeld("spine", Vector3.UnitX, 0.2f).WithOptions(Once));
        _system.WithClip("Stop.fvclip", static clip => clip.WithFrames(11).WithHeld("spine", Vector3.UnitX, -0.2f).WithOptions(Once));
        _system.WithClip("Wave.fvclip", static clip => clip.WithFrames(31).WithSwing("hand_l", Vector3.UnitZ, 0.5f, 2).WithOptions(Once));
        _setup.Machines[Machine] = _machine;
    }

    public IFactDatabase Facts => _system.Facts;

    /// <summary>The saved animation written to JSON with the game's types and read back, as a save does.</summary>
    public SavedAnimation ThroughSave(SavedAnimation saved)
    {
        JsonTypeInfo info = _system.Data.Options.GetTypeInfo(typeof(SavedAnimation));
        string json = JsonSerializer.Serialize(saved, info);
        return (SavedAnimation)JsonSerializer.Deserialize(json, info)!;
    }

    public World World => _system.World;

    public Entity Hero => _hero;

    public AnimationSystem System => _built ?? throw new InvalidOperationException("Build first.");

    public CharacterLogic Logic => System.FindLogic(_hero) ?? throw new InvalidOperationException("The character has no logic.");

    public PoseGraphInstance Instance => System.FindInstance(_hero) ?? throw new InvalidOperationException("The character plays nothing.");

    /// <summary>The name of the timeline the character plays now, empty for none.</summary>
    public string PlayingTimeline => System.FindTimeline(_hero)?.Timeline.Name ?? "";

    /// <summary>Whether what plays into the scope now is the file at <paramref name="path"/>.</summary>
    public bool IsPlaying(string scope, string path)
    {
        Playables.Playable? playing = Instance.GetPlaying(scope);
        Playables.Playable? wanted = System.FindSetup(_hero)?.FindPlayable(path)?.Playable;
        return playing is not null && ReferenceEquals(playing, wanted);
    }

    private static ClipOptions Once => new() { RootMotion = RootMotionMode.None, Loop = false };

    public CharacterLogicTestsBuilder WithState(string name, SetupState? state = null)
    {
        _machine.States[name] = state ?? new SetupState();
        return this;
    }

    public CharacterLogicTestsBuilder WithEntryState(string name)
    {
        _machine.Entry = name;
        return this;
    }

    public CharacterLogicTestsBuilder WithGroup(string name, params string[] states)
    {
        _machine.Groups[name] = [.. states];
        return this;
    }

    public CharacterLogicTestsBuilder WithTransition(string from, string to, params Gameplay.Conditions.Condition[] conditions)
    {
        return WithTransition(new SetupTransition { From = from, To = to, Conditions = [.. conditions] });
    }

    public CharacterLogicTestsBuilder WithTransition(SetupTransition transition)
    {
        _machine.Transitions.Add(transition);
        return this;
    }

    /// <summary>A second machine, playing into UpperBody.</summary>
    public CharacterLogicTestsBuilder WithUpperMachine(SetupMachine machine)
    {
        machine.Scope = "UpperBody";
        _setup.Machines[Upper] = machine;
        return this;
    }

    public CharacterLogicTestsBuilder WithParameter(string name, SetupParameter parameter)
    {
        _setup.Parameters[name] = parameter;
        return this;
    }

    public CharacterLogicTestsBuilder WithMotion(string motion, string name, string plays, params string[] tags)
    {
        MotionEntry entry = new() { Name = name, Plays = plays, Tags = [.. tags.Select(static tag => new Tag(tag))] };
        AddEntry(_map, motion, entry);
        return this;
    }

    /// <summary>An entry playing a timeline of the setup, waving on the full body for <paramref name="seconds"/>, in place of a file.</summary>
    public CharacterLogicTestsBuilder WithTimelineMotion(string motion, string name, string timeline, float seconds)
    {
        TimelineLane lane = new() { Binding = "Actor", Kind = TimelineLaneKind.Play, Scope = "FullBody" };
        lane.Clips.Add(new PlayClip { Plays = "Wave.fvclip", Length = seconds, BlendIn = 0, BlendOut = 0 });
        TimelineFile file = new() { Bindings = { new TimelineBinding { Name = "Actor", Source = TimelineBindingSource.Player } }, Lanes = { lane } };
        _setup.Timelines[timeline] = file;
        AddEntry(_map, motion, new MotionEntry { Name = name, Timeline = timeline });
        return this;
    }

    public CharacterLogicTestsBuilder WithMotionTransition(string from, string to, string plays, params string[] tags)
    {
        MotionTransition transition = new() { From = from, To = to, Plays = plays, Tags = [.. tags.Select(static tag => new Tag(tag))] };
        _map.Transitions.Add(transition);
        return this;
    }

    /// <summary>A map the game pushes over the character's own, the last pushed on top.</summary>
    public CharacterLogicTestsBuilder WithPushedMap(string path, string motion, string name, string plays)
    {
        MotionMapFile map = new();
        AddEntry(map, motion, new MotionEntry { Name = name, Plays = plays });
        _system.WithMotions(path, map);
        _animator.Motions.Insert(0, path);
        return this;
    }

    public CharacterLogicTestsBuilder WithPlays(string scope, string plays)
    {
        _animator.Plays[scope] = plays;
        return this;
    }

    public CharacterLogicTestsBuilder Build()
    {
        _system.WithSetup(Setup, _setup).WithMotions(Map, _map);
        CharacterFile file = new() { Skeleton = AnimationSystemTestsBuilder.BodySkeleton, Setup = Setup, Motions = [Map] };
        _system.WithCharacterFile(CharacterPath, file);
        _system.WithAnimator(AnimationSystemTestsBuilder.Body, _animator, out _hero).WithParameters(_hero, _parameters);
        _built = _system.Build();
        return this;
    }

    public void Play(float seconds, int frames = 1)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            System.Play(seconds);
        }
    }

    public void SetParameter(string name, float value)
    {
        _system.World.Get<AnimationParameters>(_hero).Values[name] = value;
    }

    public void SetTags(params string[] tags)
    {
        _system.World.Get<AnimationParameters>(_hero).Tags = [.. tags.Select(static tag => new Tag(tag))];
    }

    /// <summary>Gives the hero these tags, in place of those given before, as modifiers, outfits and abilities grant them.</summary>
    public void GrantTags(params string[] tags)
    {
        Tag[] granted = [.. tags.Select(static tag => new Tag(tag))];
        GrantedTags.Replace(_system.World, _hero, _granted, granted);
        _granted = granted;
    }

    /// <summary>Takes the motion maps the game pushed off, the character file's left.</summary>
    public void PopMaps()
    {
        _system.World.Get<Animator>(_hero).Motions.Clear();
    }

    public void Dispose()
    {
        _built?.Dispose();
        _system.Dispose();
    }

    private static void AddEntry(MotionMapFile map, string motion, MotionEntry entry)
    {
        if (!map.Motions.TryGetValue(motion, out List<MotionEntry>? entries))
        {
            entries = [];
            map.Motions[motion] = entries;
        }

        entries.Add(entry);
    }
}
