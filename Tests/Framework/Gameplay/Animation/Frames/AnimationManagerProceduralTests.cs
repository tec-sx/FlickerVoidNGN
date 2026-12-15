using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Framework.Gameplay.Animation.Tests.Frames;

public sealed class AnimationManagerProceduralTests : IDisposable
{
    private const string Body = AnimationManagerTestsBuilder.Body;
    private const string Hero = "Hero.slcharacter";
    private const string Layered = "Layered.slanim";

    private const string HeroLimbs = """
        "Arm.Left": { "root": "arm_l", "end": "hand_l", "solver": "chain" },
        "Leg.Left": { "root": "pelvis", "end": "leg_l", "solver": "chain" },
        "Leg.Right": { "root": "pelvis", "end": "leg_r", "solver": "chain" }
        """;

    private static readonly Quaternion FacingX = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);

    private readonly AnimationManagerTestsBuilder _builder = new AnimationManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void GivesTheCharacterTheRigOfTheCharacterFileItsAnimatorNames()
    {
        _builder.WithFile(Hero, HeroFile());
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Character(HeroAnimator());

        _builder.Frame(0.1f);

        CharacterRig? rig = animation.Animators.Find(hero)!.Instance.Rig;
        rig.Should().NotBeNull();
        rig!.Limbs.Keys.Should().BeEquivalentTo(new[] { "Arm.Left", "Leg.Left", "Leg.Right" });
        rig.Impulses.Should().ContainKey("Flinch");
    }

    [Fact]
    public void TakesTheSetupAndSkeletonTheCharacterFileNamesWhenItsAnimatorNamesNone()
    {
        string setup = "\"setup\": \"" + Layered + "\",";
        _builder.WithFile(Layered, AnimationManagerTestsBuilder.LayeredSetupJson()).WithFile(Hero, HeroFile(extra: setup));
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Character(HeroAnimator());

        _builder.Frame(0.1f);

        PoseGraphInstance instance = animation.Animators.Find(hero)!.Instance;
        instance.Graph.Scopes.Should().Equal("FullBody", "UpperBody");
    }

    [Fact]
    public void MakesTheCharacterAgainWithItsNewRigWhenItsFileChanges()
    {
        _builder.WithFile(Hero, HeroFile());
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Character(HeroAnimator());
        _builder.Frame(0.1f);
        string legs = """
            "Leg.Left": { "root": "pelvis", "end": "leg_l", "solver": "chain" },
            "Leg.Right": { "root": "pelvis", "end": "leg_r", "solver": "chain" }
            """;
        _builder.Files.Change(Hero, HeroFile(limbs: legs));

        _builder.NotifyChanged(Hero);
        _builder.Frame(0.1f);

        animation.Animators.Find(hero)!.Instance.Rig!.Limbs.Keys.Should().BeEquivalentTo(new[] { "Leg.Left", "Leg.Right" });
    }

    [Fact]
    public void PlacesTheProceduralInputsWhereTheCharacterStands()
    {
        AnimationManager animation = _builder.Build();
        Transform placed = AnimationManagerTestsBuilder.At(new Vector3(2, 0, 3), FacingX, 2);
        Entity hero = _builder.Character(BodyAnimator(), placed);

        _builder.Frame(0.1f);

        ProceduralInputs inputs = animation.Animators.Find(hero)!.Instance.Inputs;
        inputs.ToWorld(Vector3.Zero).Should().BeApproximately(new Vector3(2, 0, 3), 1e-5f);
        inputs.ToWorld(Vector3.UnitZ).Should().BeApproximately(new Vector3(4, 0, 3), 1e-5f, "the character faces X at twice its size");
        inputs.UnitsPerMetre.Should().BeApproximately(0.5f, 1e-6f);
    }

    [Fact]
    public void GivesTheTargetsTheGameNamesInTheCharactersSkeletonSpace()
    {
        AnimationManager animation = _builder.Build();
        Transform placed = AnimationManagerTestsBuilder.At(new Vector3(2, 0, 3), FacingX);
        Entity hero = _builder.Character(BodyAnimator(), placed);
        AnimationTarget look = AnimationTarget.At(new Vector3(4, 1.5f, 3), 0.5f);
        animation.Animators.SetTarget(hero, AnimationTargets.Look, look);

        _builder.Frame(0.1f);

        ProceduralInputs inputs = animation.Animators.Find(hero)!.Instance.Inputs;
        inputs.TryGetTarget(AnimationTargets.Look, out RigTarget target).Should().BeTrue();
        target.Position.Should().BeApproximately(new Vector3(0, 1.5f, 2), 1e-5f, "two metres ahead of a character facing X");
        target.Weight.Should().Be(0.5f);
        target.HasRotation.Should().BeFalse();
    }

    [Fact]
    public void DropsATargetTheGameClears()
    {
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Character(BodyAnimator());
        animation.Animators.SetTarget(hero, AnimationTargets.Look, AnimationTarget.At(Vector3.One));
        _builder.Frame(0.1f);

        animation.Animators.ClearTarget(hero, AnimationTargets.Look).Should().BeTrue();
        _builder.Frame(0.1f);

        animation.Animators.Find(hero)!.Instance.Inputs.Targets.Should().BeEmpty();
    }

    [Fact]
    public void KeepsTheTargetsTheGameSetBeforeTheCharacterWasMade()
    {
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Character(BodyAnimator());
        animation.Animators.SetTarget(hero, AnimationTargets.Look, AnimationTarget.At(Vector3.One));

        _builder.Frame(0.1f);

        animation.Animators.Find(hero)!.Instance.Inputs.Targets.Should().ContainKey(AnimationTargets.Look);
    }

    [Fact]
    public void StartsTheImpulsesSentForTheCharacterForOneFrame()
    {
        _builder.WithFile(Hero, HeroFile());
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Character(HeroAnimator(), AnimationManagerTestsBuilder.At(Vector3.Zero, FacingX));
        Entity other = _builder.Character(HeroAnimator());
        _builder.Frame(0.1f);

        animation.Animators.SendImpulse(hero, "Flinch", Vector3.UnitX, 0.5f).Should().BeTrue();
        _builder.Frame(0.1f);

        List<StartedImpulse> started = animation.Animators.Find(hero)!.Instance.Inputs.Impulses;
        started.Should().ContainSingle();
        started[0].Name.Should().Be("Flinch");
        started[0].Direction.Should().BeApproximately(Vector3.UnitZ, 1e-5f, "X of the world is ahead of a character facing it");
        started[0].Strength.Should().Be(0.5f);
        animation.Animators.Find(other)!.Instance.Inputs.Impulses.Should().BeEmpty();
        _builder.Frame(0.1f);
        animation.Animators.Find(hero)!.Instance.Inputs.Impulses.Should().BeEmpty();
    }

    [Fact]
    public void KeepsAnImpulseSentWhileTheGameIsPausedForItsNextFrame()
    {
        _builder.WithFile(Hero, HeroFile());
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Character(HeroAnimator());
        _builder.Frame(0.1f);

        animation.Animators.SendImpulse(hero, "Flinch", Vector3.UnitX, 1);
        _builder.Frame(0);
        _builder.Frame(0.1f);

        animation.Animators.Find(hero)!.Instance.Inputs.Impulses.Should().ContainSingle();
    }

    [Fact]
    public void SendsNoImpulseBeforeTheCharacterIsMade()
    {
        _builder.WithFile(Hero, HeroFile());
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Character(HeroAnimator());

        animation.Animators.SendImpulse(hero, "Flinch", Vector3.UnitX, 1).Should().BeFalse();
    }

    [Fact]
    public void MeasuresHowTheCharacterMovesAndTurnsInItsSkeletonSpace()
    {
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Character(BodyAnimator());
        _builder.Frame(0.1f);

        for (int frame = 1; frame <= 20; frame++)
        {
            Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, frame * 0.05f);
            Transform place = AnimationManagerTestsBuilder.At(new Vector3(0, 0, frame * 0.1f), turned);
            _builder.Transforms.SetLocal(hero, place);
            _builder.Frame(0.1f);
        }

        ProceduralInputs inputs = animation.Animators.Find(hero)!.Instance.Inputs;
        inputs.Velocity.Length().Should().BeApproximately(1, 0.05f);
        inputs.TurnRate.Should().BeApproximately(0.5f, 0.02f, "a twentieth of a radian to its left every tenth of a second");
    }

    private static AnimatorDescription BodyAnimator()
    {
        AnimatorDescription description = new AnimatorDescription();
        description.Model = Body;
        return description;
    }

    private static AnimatorDescription HeroAnimator()
    {
        AnimatorDescription description = BodyAnimator();
        description.Character = Hero;
        return description;
    }

    /// <summary>A character on the body's skeleton file whose left arm and legs are limbs, with a flinch through its spine.</summary>
    private static string HeroFile(string limbs = HeroLimbs, string extra = "")
    {
        return "{ " + extra + " \"skeleton\": \"" + AnimationManagerTestsBuilder.BodySkeleton + "\", \"ik\": { \"limbs\": { " + limbs
            + " } }, \"impulses\": { \"Flinch\": { \"joints\": [ { \"joint\": \"spine\", \"weight\": 1 } ] } } }";
    }
}
