using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Procedural;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Entities;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Frames;

public sealed class AnimationSystemProceduralTests : IDisposable
{
    private const string Body = AnimationSystemTestsBuilder.Body;
    private const string Hero = "Hero.fvcharacter";
    private const string Layered = "Layered.fvanim";

    private static readonly Quaternion FacingX = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);

    private readonly AnimationSystemTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void GivesTheCharacterTheRigOfTheCharacterFileItsAnimatorNames()
    {
        _builder.WithCharacterFile(Hero, HeroFile());
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out Entity hero);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        CharacterRig? rig = system.FindInstance(hero)!.Rig;
        rig.Should().NotBeNull();
        rig!.Limbs.Keys.Should().BeEquivalentTo(["Arm.Left", "Leg.Left", "Leg.Right"]);
        rig.Feet.Should().NotBeNull();
        rig.Impulses.Should().ContainKey("Flinch");
    }

    [Fact]
    public void TakesTheSetupAndSkeletonTheCharacterFileNamesWhenItsAnimatorNamesNone()
    {
        CharacterFile file = HeroFile();
        file.Setup = Layered;
        _builder.WithSetup(Layered, AnimationSystemTestsBuilder.LayeredSetup()).WithCharacterFile(Hero, file);
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out Entity hero);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        PoseGraph graph = system.FindInstance(hero)!.Graph;
        graph.Scopes.Should().Equal("FullBody", "UpperBody");
    }

    [Fact]
    public void MakesTheCharacterAgainWithItsNewRigWhenItsFileChanges()
    {
        _builder.WithCharacterFile(Hero, HeroFile());
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out Entity hero);
        AnimationSystem system = _builder.Build();
        system.Play(0.1f);
        CharacterFile changed = HeroFile();
        changed.Ik.Limbs.Remove("Arm.Left");
        _builder.WithCharacterFile(Hero, changed);

        _builder.NotifyChanged(Hero);
        system.Play(0.1f);

        system.FindInstance(hero)!.Rig!.Limbs.Keys.Should().BeEquivalentTo(["Leg.Left", "Leg.Right"]);
    }

    [Fact]
    public void PlaysACharacterFileGivenInPlaceOfTheContentsAsTheEditorPreviewsEditsNotSaved()
    {
        _builder.WithCharacterFile(Hero, HeroFile());
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out Entity hero);
        AnimationSystem system = _builder.Build();
        system.Play(0.1f);
        CharacterFile edited = HeroFile();
        edited.Ik.Limbs.Remove("Arm.Left");

        system.Library!.UseCharacter(Hero, edited);
        system.Play(0.1f);

        system.FindInstance(hero)!.Rig!.Limbs.Keys.Should().BeEquivalentTo(["Leg.Left", "Leg.Right"]);
        system.Library.FindCharacter(Hero).Should().BeSameAs(edited);
    }

    [Fact]
    public void PlacesTheProceduralInputsWhereTheCharacterStands()
    {
        Transform placed = new() { Position = new Vector3(2, 0, 3), Rotation = FacingX, Scale = new Vector3(2) };
        _builder.WithAnimator(Body, new Animator(), out Entity hero, placed);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        ProceduralInputs inputs = system.FindInstance(hero)!.Inputs;
        inputs.ToWorld(Vector3.Zero).Should().BeApproximately(new Vector3(2, 0, 3), 1e-5f);
        inputs.ToWorld(Vector3.UnitZ).Should().BeApproximately(new Vector3(4, 0, 3), 1e-5f, "the character faces X at twice its size");
        inputs.UnitsPerMetre.Should().BeApproximately(0.5f, 1e-6f);
    }

    [Fact]
    public void GivesTheTargetsTheGameNamesInTheCharactersSkeletonSpace()
    {
        Transform placed = new() { Position = new Vector3(2, 0, 3), Rotation = FacingX };
        _builder.WithAnimator(Body, new Animator(), out Entity hero, placed);
        AnimationTargets targets = new();
        targets.Targets[AnimationTargets.Look] = AnimationTarget.At(new Vector3(4, 1.5f, 3), 0.5f);
        _builder.WithTargets(hero, targets);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        system.FindInstance(hero)!.Inputs.TryGetTarget(AnimationTargets.Look, out RigTarget target).Should().BeTrue();
        target.Position.Should().BeApproximately(new Vector3(0, 1.5f, 2), 1e-5f, "two metres ahead of a character facing X");
        target.Weight.Should().Be(0.5f);
        target.HasRotation.Should().BeFalse();
    }

    [Fact]
    public void DropsATargetTheGameNoLongerNames()
    {
        _builder.WithAnimator(Body, new Animator(), out Entity hero);
        AnimationTargets targets = new();
        targets.Targets[AnimationTargets.Look] = AnimationTarget.At(Vector3.One);
        _builder.WithTargets(hero, targets);
        AnimationSystem system = _builder.Build();
        system.Play(0.1f);

        targets.Targets.Clear();
        system.Play(0.1f);

        system.FindInstance(hero)!.Inputs.Targets.Should().BeEmpty();
    }

    [Fact]
    public void CastsARayDownUnderEachFootForTheGroundIgnoringTheCharactersOwnBody()
    {
        FlatGround ground = new(height: 0.2f);
        _builder.WithGround(ground).WithCharacterFile(Hero, HeroFile());
        Transform placed = new() { Position = new Vector3(5, 0, 0) };
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out Entity hero, placed);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        ground.Casts.Should().HaveCount(2);
        ground.Casts[0].Ray.Origin.Should().BeApproximately(new Vector3(5.1f, 0.6f, 0), 1e-5f, "above the left foot at rest");
        ground.Casts[0].Ray.Direction.Should().Be(-Vector3.UnitY);
        ground.Casts[0].MaxDistance.Should().BeApproximately(1.2f, 1e-6f);
        ground.Casts[0].Ignored.Should().Be(hero);
        ProceduralInputs inputs = system.FindInstance(hero)!.Inputs;
        inputs.Ground[ProceduralInputs.Left].Found.Should().BeTrue();
        inputs.Ground[ProceduralInputs.Left].Point.Should().BeApproximately(new Vector3(0.1f, 0.2f, 0), 1e-5f);
        inputs.Ground[ProceduralInputs.Right].Point.Should().BeApproximately(new Vector3(-0.1f, 0.2f, 0), 1e-5f);
        inputs.Ground[ProceduralInputs.Right].Normal.Should().BeApproximately(Vector3.UnitY, 1e-5f);
    }

    [Fact]
    public void CastsARayUnderEachOfAFourLeggedCharactersFeet()
    {
        FlatGround ground = new(height: 0.2f);
        CharacterFile file = HeroFile();
        file.Ik.Limbs["Arm.Right"] = new CharacterLimb { Root = "arm_r", End = "hand_r", Solver = IkSolver.Chain };
        file.Ik.Feet.FrontLeft = "Arm.Left";
        file.Ik.Feet.FrontRight = "Arm.Right";
        _builder.WithGround(ground).WithCharacterFile(Hero, file);
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out Entity hero);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        ground.Casts.Should().HaveCount(4);
        ProceduralInputs inputs = system.FindInstance(hero)!.Inputs;
        inputs.Ground[ProceduralInputs.FrontLeft].Found.Should().BeTrue();
        inputs.Ground[ProceduralInputs.FrontRight].Point.Y.Should().BeApproximately(0.2f, 1e-5f);
    }

    [Fact]
    public void IgnoresTheBodyACharacterPartIsNestedUnder()
    {
        FlatGround ground = new(height: 0);
        _builder.WithGround(ground).WithCharacterFile(Hero, HeroFile());
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out Entity hero);
        Entity mover = _builder.World.Create(new Transform());
        _builder.World.Add(hero, new NestedUnder(mover));
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        ground.Casts.Should().OnlyContain(cast => cast.Ignored == mover);
    }

    [Fact]
    public void CastsNoRaysForACharacterWithoutFeet()
    {
        FlatGround ground = new(height: 0);
        CharacterFile file = HeroFile();
        file.Ik.Feet = new CharacterFeet();
        _builder.WithGround(ground).WithCharacterFile(Hero, file);
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out _);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        ground.Casts.Should().BeEmpty();
    }

    [Fact]
    public void LeavesTheGroundUnfoundBeyondTheRaysReach()
    {
        FlatGround ground = new(height: -2);
        _builder.WithGround(ground).WithCharacterFile(Hero, HeroFile());
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out Entity hero);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        system.FindInstance(hero)!.Inputs.Ground[ProceduralInputs.Left].Found.Should().BeFalse();
    }

    [Fact]
    public void StartsTheImpulsesSentForTheCharacterForOneFrame()
    {
        _builder.WithCharacterFile(Hero, HeroFile());
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out Entity hero, new Transform { Rotation = FacingX });
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out Entity other, name: "Other");
        AnimationSystem system = _builder.Build();
        system.Play(0.1f);

        _builder.SendImpulse(new AnimationImpulse(hero, "Flinch", Vector3.UnitX, 0.5f));
        system.Play(0.1f);

        List<StartedImpulse> started = system.FindInstance(hero)!.Inputs.Impulses;
        started.Should().ContainSingle();
        started[0].Name.Should().Be("Flinch");
        started[0].Direction.Should().BeApproximately(Vector3.UnitZ, 1e-5f, "X of the world is ahead of a character facing it");
        started[0].Strength.Should().Be(0.5f);
        system.FindInstance(other)!.Inputs.Impulses.Should().BeEmpty();
        system.Play(0.1f);
        system.FindInstance(hero)!.Inputs.Impulses.Should().BeEmpty();
    }

    [Fact]
    public void KeepsAnImpulseSentWhileTheGameIsPausedForItsNextFrame()
    {
        _builder.WithCharacterFile(Hero, HeroFile());
        _builder.WithAnimator(Body, new Animator { Character = Hero }, out Entity hero);
        AnimationSystem system = _builder.Build();
        system.Play(0.1f);

        _builder.SendImpulse(new AnimationImpulse(hero, "Flinch", Vector3.UnitX));
        system.Play(0);
        system.Play(0.1f);

        system.FindInstance(hero)!.Inputs.Impulses.Should().ContainSingle();
    }

    [Fact]
    public void MeasuresHowTheCharacterMovesAndTurnsInItsSkeletonSpace()
    {
        _builder.WithAnimator(Body, new Animator(), out Entity hero);
        AnimationSystem system = _builder.Build();
        system.Play(0.1f);

        for (int frame = 1; frame <= 20; frame++)
        {
            ref Transform transform = ref _builder.World.Get<Transform>(hero);
            transform.Position = new Vector3(0, 0, frame * 0.1f);
            transform.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, frame * 0.05f);
            system.Play(0.1f);
        }

        ProceduralInputs inputs = system.FindInstance(hero)!.Inputs;
        inputs.Velocity.Length().Should().BeApproximately(1, 0.05f);
        inputs.TurnRate.Should().BeApproximately(0.5f, 0.02f, "a twentieth of a radian to its left every tenth of a second");
    }

    /// <summary>A character on the body's skeleton file whose left arm and legs are limbs, the legs its feet, with a flinch through its spine.</summary>
    private static CharacterFile HeroFile()
    {
        return new CharacterFile
        {
            Skeleton = AnimationSystemTestsBuilder.BodySkeleton,
            Ik = new CharacterIk
            {
                Limbs =
                {
                    ["Arm.Left"] = new CharacterLimb { Root = "arm_l", End = "hand_l", Solver = IkSolver.Chain },
                    ["Leg.Left"] = new CharacterLimb { Root = "pelvis", End = "leg_l", Solver = IkSolver.Chain },
                    ["Leg.Right"] = new CharacterLimb { Root = "pelvis", End = "leg_r", Solver = IkSolver.Chain },
                },
                Feet = new CharacterFeet { Left = "Leg.Left", Right = "Leg.Right" },
            },
            Impulses = { ["Flinch"] = new CharacterImpulse { Joints = { new CharacterImpulseJoint { Joint = "spine", Weight = 1 } } } },
        };
    }
}
