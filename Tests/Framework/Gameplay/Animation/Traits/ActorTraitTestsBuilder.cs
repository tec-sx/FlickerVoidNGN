using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Tests.Frames;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Tests.Traits;

/// <summary>
/// Builds the animation with the sway trait and its node registered, as an extension registers them as it loads, over the small
/// test body: the setup <see cref="Swaying"/> plays FullBody through a sway node, <see cref="Still"/> plays it alone, and the
/// actor <see cref="Hero"/> sways the right hand by half a radian on the setup it is given.
/// </summary>
internal sealed class ActorTraitTestsBuilder : IDisposable
{
    public const string Swaying = "Swaying.slanim";

    public const string Still = "Still.slanim";

    public const string Hero = "Hero.slactor";

    private readonly AnimationManagerTestsBuilder _manager = new();
    private string _swayFields = "";

    public SwayTrait Sway { get; } = new();

    public AnimationManagerTestsBuilder Manager => _manager;

    public AnimationManager Animation => _manager.Animation;

    /// <summary>Gives the sway node the fields, such as <c>"farthestLod": 1</c>.</summary>
    public ActorTraitTestsBuilder WithSwayNode(string fields)
    {
        _swayFields = ", " + fields;
        return this;
    }

    public ActorTraitTestsBuilder WithHero(string setup, string block = """{ "joint": "hand_r", "amount": 0.5 }""")
    {
        string sway = block.Length == 0 ? "" : ", \"" + SwayTrait.Block + "\": " + block;
        _manager.WithFile(Hero, "{ \"skeleton\": \"" + AnimationManagerTestsBuilder.BodySkeleton + "\", \"setup\": \"" + setup + "\"" + sway + " }");
        return this;
    }

    public ActorTraitTestsBuilder WithWorkers(int workers)
    {
        _manager.WithWorkers(workers);
        return this;
    }

    public AnimationManager Build()
    {
        _manager.WithFile(Swaying, Setup("{ \"type\": \"sway\", \"id\": \"sway\"" + _swayFields + " }"));
        _manager.WithFile(Still, AnimationManagerTestsBuilder.LayeredSetupJson());
        AnimationManager animation = _manager.Build();
        animation.Types.RegisterTrait(Sway);
        animation.Types.RegisterNode("sway", Sway.CreateNode);
        return animation;
    }

    /// <summary>An actor playing the hero file on the body, or the body alone when <paramref name="file"/> is false.</summary>
    public Entity Actor(bool file = true)
    {
        AnimatorDescription description = new();
        description.Model = AnimationManagerTestsBuilder.Body;
        if (file)
        {
            description.Actor = Hero;
        }
        else
        {
            description.Setup = Swaying;
            description.Skeleton = AnimationManagerTestsBuilder.BodySkeleton;
        }

        return _manager.Actor(description);
    }

    public void Frame(float seconds, int frames = 1)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            _manager.Frame(seconds);
        }
    }

    /// <summary>What the actor's animator keeps of the sway trait; null when it keeps nothing.</summary>
    public SwayState? State(Entity actor) => Animation.Animators.Find(actor)!.Instance.Inputs.GetTrait(Sway.Slot) as SwayState;

    public object? RigPart(Entity actor) => Animation.Animators.Find(actor)!.Instance.Rig?.GetTrait(Sway.Slot);

    /// <summary>The actor file the text holds, read with the sway trait registered in <paramref name="types"/>.</summary>
    public static ActorFile ReadActor(string json, AnimationTypes types)
    {
        TagRegistry tags = new();
        AnimationReader reader = new("Test", tags, new RuleTypes(tags), types);
        using JsonDocument document = JsonDocument.Parse(json);
        ActorFile file = new();
        file.Read(document.RootElement, reader);
        reader.Problems.Should().BeEmpty();
        return file;
    }

    public void Dispose()
    {
        _manager.Dispose();
    }

    private static string Setup(string node) => """
        {
          "skeleton": "Body.slskeleton",
          "scopes": ["FullBody"],
          "nodes": [ { "type": "scope", "id": "full", "scope": "FullBody" }, NODE, { "type": "output", "id": "output" } ],
          "links": [ { "from": "full", "to": "sway", "input": "Pose" }, { "from": "sway", "to": "output", "input": "Pose" } ]
        }
        """.Replace("NODE", node, StringComparison.Ordinal);
}
