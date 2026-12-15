using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Tests.Frames;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Tests.Logic;

/// <summary>
/// An Animation Manager playing one character of the test body whose setup is <see cref="AnimationManagerTestsBuilder.LayeredSetupJson"/>
/// with the parameters, machines and timelines added, by a character file naming <see cref="Map"/>, the motion map entries and
/// transitions added. Its clips: Idle, Walk and Drunk Walk loop for a second; Start, Stop and Wave play once, a third of a
/// second, a third and a second. The tags the tests use are declared: Status.Drunk, Status.Falling, Gesture.Wave, Stop and Hero.Dead.
/// </summary>
internal sealed class CharacterLogicTestsBuilder : IDisposable
{
    public const string Machine = "Locomotion";

    public const string Upper = "Gestures";

    public const string Map = "Hero.slmotions";

    public const string Setup = "Logic.slanim";

    public const ulong HeroId = 7;

    private const string CharacterPath = "Hero.slcharacter";

    private readonly AnimationManagerTestsBuilder _manager = new AnimationManagerTestsBuilder();
    private readonly AnimatorDescription _animator = new AnimatorDescription();
    private readonly List<string> _states = new List<string>();
    private readonly List<string> _groups = new List<string>();
    private readonly List<string> _transitions = new List<string>();
    private readonly List<string> _parameters = new List<string>();
    private readonly List<string> _timelines = new List<string>();
    private readonly Dictionary<string, List<string>> _motions = new Dictionary<string, List<string>>(StringComparer.Ordinal);
    private readonly List<string> _motionTransitions = new List<string>();
    private readonly List<Tag> _granted = new List<Tag>();
    private string _entry = "";
    private string _upper = "";
    private Entity _hero = Entity.None;

    public CharacterLogicTestsBuilder()
    {
        ClipOptions once = new ClipOptions();
        once.RootMotion = RootMotionMode.None;
        once.Loop = false;
        _manager.WithClip("Idle.slclip", clip => clip.WithFrames(31).WithHeld("spine", Vector3.UnitX, 0.1f));
        _manager.WithClip("Walk.slclip", clip => clip.WithFrames(31).WithSwing("leg_l", Vector3.UnitX, 0.5f, 1));
        _manager.WithClip("Drunk Walk.slclip", clip => clip.WithFrames(31).WithSwing("leg_l", Vector3.UnitX, 0.8f, 1));
        _manager.WithClip("Start.slclip", clip => clip.WithFrames(11).WithHeld("spine", Vector3.UnitX, 0.2f).WithOptions(once));
        _manager.WithClip("Stop.slclip", clip => clip.WithFrames(11).WithHeld("spine", Vector3.UnitX, -0.2f).WithOptions(once));
        _manager.WithClip("Wave.slclip", clip => clip.WithFrames(31).WithSwing("hand_l", Vector3.UnitZ, 0.5f, 2).WithOptions(once));
        _manager.Tags.Declare("Status.Drunk");
        _manager.Tags.Declare("Status.Falling");
        _manager.Tags.Declare("Gesture.Wave");
        _manager.Tags.Declare("Stop");
        _manager.Tags.Declare("Hero.Dead");
        _animator.Character = CharacterPath;
        _animator.Model = AnimationManagerTestsBuilder.Body;
    }

    public AnimationManagerTestsBuilder Manager
    {
        get
        {
            return _manager;
        }
    }

    public AnimationManager Animation
    {
        get
        {
            return _manager.Animation;
        }
    }

    public Entity Hero
    {
        get
        {
            return _hero;
        }
    }

    public AnimatedCharacter Character
    {
        get
        {
            return Animation.Animators.Find(_hero) ?? throw new InvalidOperationException("The character plays nothing.");
        }
    }

    public CharacterLogic Logic
    {
        get
        {
            return Character.Logic ?? throw new InvalidOperationException("The character has no logic.");
        }
    }

    public PoseGraphInstance Instance
    {
        get
        {
            return Character.Instance;
        }
    }

    /// <summary>The name of the timeline the character plays now, empty for none.</summary>
    public string PlayingTimeline
    {
        get
        {
            TimelinePlay? play = Animation.Timelines.Find(_hero);
            if (play is null)
            {
                return "";
            }

            return play.Timeline.Name;
        }
    }

    /// <summary>Whether what plays into the scope now is the file at <paramref name="path"/>.</summary>
    public bool IsPlaying(string scope, string path)
    {
        return Character.IsPlaying(scope, path);
    }

    /// <summary>A state of the machine; <paramref name="json"/> is the state's own fields, as <c>{ "plays": "Wave.slclip" }</c>.</summary>
    public CharacterLogicTestsBuilder WithState(string name, string json = "{}")
    {
        _states.Add(Quote(name) + ": " + json);
        return this;
    }

    public CharacterLogicTestsBuilder WithEntryState(string name)
    {
        _entry = name;
        return this;
    }

    public CharacterLogicTestsBuilder WithGroup(string name, params string[] states)
    {
        _groups.Add(Quote(name) + ": " + Strings(states));
        return this;
    }

    /// <summary>A transition between states (from no name, any state), taken once each of the conditions, as JSON, holds.</summary>
    public CharacterLogicTestsBuilder WithTransition(string from, string to, params string[] conditions)
    {
        string json = "{ \"from\": " + Quote(from) + ", \"to\": " + Quote(to) + ", \"conditions\": [" + string.Join(", ", conditions) + "] }";
        return WithTransition(json);
    }

    /// <summary>A transition written out whole, as <c>{ "from": "Idle", "to": "Walk", "heldFor": 0.25 }</c>.</summary>
    public CharacterLogicTestsBuilder WithTransition(string json)
    {
        _transitions.Add(json);
        return this;
    }

    /// <summary>A second machine, playing into UpperBody; <paramref name="json"/> is its states and transitions.</summary>
    public CharacterLogicTestsBuilder WithUpperMachine(string json)
    {
        _upper = "\"" + Upper + "\": { \"scope\": \"UpperBody\", " + json + " }";
        return this;
    }

    public CharacterLogicTestsBuilder WithParameter(string name, string json)
    {
        _parameters.Add(Quote(name) + ": " + json);
        return this;
    }

    public CharacterLogicTestsBuilder WithMotion(string motion, string name, string plays, params string[] tags)
    {
        string entry = "{ \"name\": " + Quote(name) + ", \"plays\": " + Quote(plays) + ", \"tags\": " + Strings(tags) + " }";
        AddEntry(motion, entry);
        return this;
    }

    /// <summary>An entry playing a timeline of the setup, waving on the full body for <paramref name="seconds"/>, in place of a file.</summary>
    public CharacterLogicTestsBuilder WithTimelineMotion(string motion, string name, string timeline, float seconds)
    {
        string json = Quote(timeline) + """
            : {
              "bindings": [ { "name": "Actor", "source": "player" } ],
              "lanes": [ { "binding": "Actor", "kind": "play", "scope": "FullBody", "clips": [ { "type": "play", "plays": "Wave.slclip", "length": LENGTH, "blendIn": 0, "blendOut": 0 } ] } ]
            }
            """;
        string text = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _timelines.Add(json.Replace("LENGTH", text, StringComparison.Ordinal));
        AddEntry(motion, "{ \"name\": " + Quote(name) + ", \"timeline\": " + Quote(timeline) + " }");
        return this;
    }

    public CharacterLogicTestsBuilder WithMotionTransition(string from, string to, string plays, params string[] tags)
    {
        _motionTransitions.Add("{ \"from\": " + Quote(from) + ", \"to\": " + Quote(to) + ", \"plays\": " + Quote(plays) + ", \"tags\": " + Strings(tags) + " }");
        return this;
    }

    /// <summary>A map the game pushes over the character's own, the last pushed on top.</summary>
    public CharacterLogicTestsBuilder WithPushedMap(string path, string motion, string name, string plays)
    {
        string json = "{ \"motions\": { " + Quote(motion) + ": [ { \"name\": " + Quote(name) + ", \"plays\": " + Quote(plays) + " } ] } }";
        _manager.WithFile(path, json);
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
        _manager.WithFile(Setup, AnimationManagerTestsBuilder.LayeredSetupJson(AnimationManagerTestsBuilder.BodySkeleton, SetupFields()));
        _manager.WithFile(Map, MapJson());
        string character = "{ \"skeleton\": " + Quote(AnimationManagerTestsBuilder.BodySkeleton) + ", \"setup\": " + Quote(Setup) + ", \"motions\": [" + Quote(Map) + "] }";
        _manager.WithFile(CharacterPath, character);
        _manager.Build();
        _hero = _manager.Character(_animator, null, HeroId);
        return this;
    }

    public void Play(float seconds, int frames = 1)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            _manager.Frame(seconds);
        }
    }

    public void SetParameter(string name, float value)
    {
        Animation.Animators.SetParameter(_hero, name, value);
    }

    /// <summary>Gives the hero these tags in the game's tag table, in place of those given before, as modifiers, outfits and abilities grant them.</summary>
    public void GrantTags(params string[] tags)
    {
        for (int index = 0; index < _granted.Count; index++)
        {
            _manager.EntityTags.Revoke(_hero, _granted[index]);
        }

        _granted.Clear();
        for (int index = 0; index < tags.Length; index++)
        {
            Tag tag = _manager.Tags.Get(tags[index]);
            _manager.EntityTags.Grant(_hero, tag);
            _granted.Add(tag);
        }
    }

    public void SetFact(string fact)
    {
        Tag tag = _manager.Tags.Get(fact);
        _manager.Facts.Set(tag, FactValue.From(true));
    }

    /// <summary>Takes the motion maps the game pushed off, the character file's left.</summary>
    public void PopMaps()
    {
        Animation.Animators.GetDescription(_hero).Motions.Clear();
    }

    public void Dispose()
    {
        _manager.Dispose();
    }

    /// <summary>A parameter compared with a value, as a condition's JSON.</summary>
    public static string Faster(float speed)
    {
        string value = speed.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return "{ \"type\": \"parameter\", \"parameter\": \"Speed\", \"compare\": \"greater\", \"value\": " + value + " }";
    }

    public static string HasTag(string tag)
    {
        return "{ \"type\": \"animationTag\", \"tag\": " + Quote(tag) + " }";
    }

    public static string Done()
    {
        return "{ \"type\": \"stateDone\" }";
    }

    public static string Quote(string text)
    {
        return "\"" + text + "\"";
    }

    private string SetupFields()
    {
        StringBuilder json = new StringBuilder();
        json.Append(",\n  \"parameters\": { ").Append(string.Join(", ", _parameters)).Append(" },\n");
        json.Append("  \"machines\": { \"").Append(Machine).Append("\": { \"scope\": \"FullBody\", \"entry\": ").Append(Quote(_entry));
        json.Append(", \"states\": { ").Append(string.Join(", ", _states)).Append(" }");
        json.Append(", \"groups\": { ").Append(string.Join(", ", _groups)).Append(" }");
        json.Append(", \"transitions\": [ ").Append(string.Join(", ", _transitions)).Append(" ] }");
        if (_upper.Length > 0)
        {
            json.Append(", ").Append(_upper);
        }

        json.Append(" },\n  \"timelines\": { ").Append(string.Join(", ", _timelines)).Append(" }");
        return json.ToString();
    }

    private string MapJson()
    {
        StringBuilder json = new StringBuilder();
        json.Append("{ \"motions\": { ");
        bool first = true;
        foreach (KeyValuePair<string, List<string>> pair in _motions)
        {
            if (!first)
            {
                json.Append(", ");
            }

            first = false;
            json.Append(Quote(pair.Key)).Append(": [ ").Append(string.Join(", ", pair.Value)).Append(" ]");
        }

        json.Append(" }, \"transitions\": [ ").Append(string.Join(", ", _motionTransitions)).Append(" ] }");
        return json.ToString();
    }

    private void AddEntry(string motion, string entry)
    {
        List<string>? entries;
        if (!_motions.TryGetValue(motion, out entries))
        {
            entries = new List<string>();
            _motions[motion] = entries;
        }

        entries.Add(entry);
    }

    private static string Strings(string[] texts)
    {
        StringBuilder json = new StringBuilder();
        json.Append('[');
        for (int index = 0; index < texts.Length; index++)
        {
            if (index > 0)
            {
                json.Append(", ");
            }

            json.Append(Quote(texts[index]));
        }

        json.Append(']');
        return json.ToString();
    }
}
