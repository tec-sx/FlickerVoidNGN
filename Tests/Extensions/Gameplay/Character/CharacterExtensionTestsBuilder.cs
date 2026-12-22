using System;
using System.Numerics;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests.Frames;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Gameplay.Physics.Bodies;
using Straylight.Framework.Gameplay.Physics.Shapes;

namespace Straylight.Extensions.Gameplay.Character.Tests;

/// <summary>
/// The Animation tests' manager (<see cref="AnimationManagerTestsBuilder"/>) with the Character extension loaded as it is made,
/// before any file is read, finding the ground in its physics; and the Hero, a character on the small test body whose left arm
/// and legs are limbs, the legs its feet, posed by <see cref="Standing"/>, a setup whose one node stands the feet.
/// </summary>
internal sealed class CharacterExtensionTestsBuilder : IDisposable
{
    public const string Hero = "Hero.slcharacter";

    public const string Standing = "Standing.slanim";

    public const string HeroLimbs = """
        "Arm.Left": { "root": "arm_l", "end": "hand_l", "solver": "chain" },
        "Leg.Left": { "root": "pelvis", "end": "leg_l", "solver": "chain" },
        "Leg.Right": { "root": "pelvis", "end": "leg_r", "solver": "chain" }
        """;

    public const string HeroFeet = """{ "left": "Leg.Left", "right": "Leg.Right" }""";

    private const string StandingSetup = """
        {
          "skeleton": "Body.slskeleton",
          "scopes": ["FullBody"],
          "nodes": [ { "type": "scope", "id": "full", "scope": "FullBody" }, { "type": "feet", "id": "feet" }, { "type": "output", "id": "output" } ],
          "links": [ { "from": "full", "to": "feet", "input": "Pose" }, { "from": "feet", "to": "output", "input": "Pose" } ]
        }
        """;

    private readonly AnimationManagerTestsBuilder _manager = new();
    private bool _physics = true;

    public CharacterExtensionTestsBuilder()
    {
        _manager.WithFile(Standing, StandingSetup);
    }

    public CharacterExtension Extension { get; } = new();

    public AnimationManagerTestsBuilder Manager => _manager;

    public AnimationManager Animation => _manager.Animation;

    public CharacterTrait Trait => Extension.Trait ?? throw new InvalidOperationException("Build first.");

    public CharacterExtensionTestsBuilder WithFile(string path, string text)
    {
        _manager.WithFile(path, text);
        return this;
    }

    /// <summary>Loads the extension with no physics, as a game without bodies does.</summary>
    public CharacterExtensionTestsBuilder WithoutPhysics()
    {
        _physics = false;
        return this;
    }

    /// <summary>Options for a game with no presentation, reading files from an empty folder in memory, listing <paramref name="modules"/>.</summary>
    public static GameOptions CreateOptions(params GameModule[] modules)
    {
        GameOptions options = new();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { new MemoryLogOutput(16, 4096) };
        options.Engine.Resources.Sources = new IFileSource[] { new MemoryFileSource("content") };
        options.Presentation = false;
        options.Modules = modules;
        return options;
    }

    public AnimationManager Build()
    {
        AnimationManager animation = _manager.Build();
        PhysicsManager? physics = null;
        if (_physics)
        {
            physics = _manager.Physics;
        }

        Extension.Load(animation, physics, _manager.Transforms, _manager.Entities);
        return animation;
    }

    /// <summary>A still floor whose top is at <paramref name="height"/>, wide enough for every test.</summary>
    public void Floor(float height)
    {
        Entity floor = _manager.Place(new Vector3(0, height - 0.5f, 0));
        ShapeHandle shape = _manager.Physics.Shapes.AddBox(new Vector3(20, 0.5f, 20));
        _manager.Physics.AddBody(floor, BodyDescription.Of(BodyKindType.Static, shape));
    }

    /// <summary>The Hero on the small test body, where <paramref name="place"/> puts it (at the origin when none).</summary>
    public Entity Character(Transform? place = null)
    {
        AnimatorDescription description = new();
        description.Model = AnimationManagerTestsBuilder.Body;
        description.Actor = Hero;
        return _manager.Actor(description, place);
    }

    public void Frame(float seconds)
    {
        _manager.Frame(seconds);
    }

    /// <summary>Where the character's feet stand; null for one without feet.</summary>
    public FeetState? Feet(Entity character)
    {
        return Animation.Animators.GetTrait(character, Trait.Slot) as FeetState;
    }

    /// <summary>What the extension found on the character's body; null when its file has neither feet nor a style.</summary>
    public CharacterRigging? Rigging(Entity character)
    {
        ActorRig rig = Animation.Animators.GetRig(character) ?? throw new InvalidOperationException("The character has no rig.");
        return Trait.FindRigging(rig);
    }

    /// <summary>The Hero's file on the body's skeleton file, posed by <see cref="Standing"/> unless <paramref name="extra"/> names another setup.</summary>
    public static string HeroFile(string limbs = HeroLimbs, string feet = HeroFeet, string extra = "")
    {
        string setup = "\"setup\": \"" + Standing + "\",";
        if (extra.Contains("\"setup\"", StringComparison.Ordinal))
        {
            setup = "";
        }

        string blocks = "";
        if (feet.Length > 0)
        {
            blocks = ", \"feet\": " + feet;
        }

        return "{ " + setup + extra + " \"skeleton\": \"" + AnimationManagerTestsBuilder.BodySkeleton + "\", \"ik\": { \"limbs\": { " + limbs + " } }" + blocks + " }";
    }

    public void Dispose()
    {
        _manager.Dispose();
    }
}
