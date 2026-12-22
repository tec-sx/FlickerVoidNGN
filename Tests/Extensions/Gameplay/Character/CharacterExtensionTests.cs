using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Stances;
using Straylight.Extensions.Gameplay.Character.Styles;
using Straylight.Extensions.Gameplay.Character.Warps;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Tests;
using Straylight.Framework.Gameplay.Animation.Tests.Frames;
using Straylight.Framework.Gameplay.Physics.Bodies;
using Straylight.Framework.Gameplay.Physics.Layers;
using Straylight.Framework.Gameplay.Physics.Shapes;
using Straylight.Framework.Presentation.Direction.Cameras;

namespace Straylight.Extensions.Gameplay.Character.Tests;

public sealed class CharacterExtensionTests : IDisposable
{
    private const string Hero = CharacterExtensionTestsBuilder.Hero;

    private readonly CharacterExtensionTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LoadingGivesTheAnimationTheTraitTheNodesTheStanceAndTheFootsteps()
    {
        AnimationManager animation = _builder.Build();

        AnimationTypes types = animation.Types;
        types.FindTrait(CharacterTrait.TraitName).Should().BeSameAs(_builder.Extension.Trait);
        types.CreateNode("feet").Should().BeOfType<FeetNode>();
        types.CreateNode("lean").Should().BeOfType<LeanNode>();
        types.CreateNode("locomotionStyle").Should().BeOfType<LocomotionStyleNode>();
        types.CreateNode("strideWarp").Should().BeOfType<StrideWarpNode>();
        types.CreateNode("orientationWarp").Should().BeOfType<OrientationWarpNode>();
        types.CreateNode("steeringWarp").Should().BeOfType<SteeringWarpNode>();
        types.CreateNode("slopeWarp").Should().BeOfType<SlopeWarpNode>();
        types.FindPhases(BlendSpaceFile.Footsteps).Should().BeOfType<FootstepPhases>();
        types.IsActorFile("People/Keeper" + CharacterTrait.Extension).Should().BeTrue("a character file is an actor file with feet and a style");
        Action stance = () => types.RegisterTimelineBlock(TimelineStance.Name, TimelineStance.Create);
        stance.Should().Throw<InvalidOperationException>("the stance block is the extension's already");
        animation.Timelines.RemoveFinder(_builder.Extension.Stances!).Should().BeTrue("the timelines ask where characters stand");
    }

    [Fact]
    public void UnloadingLeavesTheTimelinesToFindTheirPlacesAlone()
    {
        AnimationManager animation = _builder.Build();

        _builder.Extension.Unload();

        animation.Timelines.RemoveFinder(_builder.Extension.Stances!).Should().BeFalse();
    }

    [Fact]
    public void AGameListingTheExtensionLoadsItIntoItsAnimation()
    {
        CharacterExtension extension = new();

        using Game game = Game.Create(CharacterExtensionTestsBuilder.CreateOptions(extension));

        game.Modules.Get<CharacterExtension>().Should().BeSameAs(extension);
        extension.Name.Should().Be("Character");
        game.Animation.Types.FindTrait(CharacterTrait.TraitName).Should().BeSameAs(extension.Trait);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MeasuresTheFeetsDistancesFromThePictureShownUnlessTheGameSaysOtherwise(bool fromPicture)
    {
        CharacterExtension extension = new();
        GameOptions options = CharacterExtensionTestsBuilder.CreateOptions(extension);
        options.Presentation = true;
        using Game game = Game.Create(options);
        Vector3 set = new(9, 9, 9);
        extension.Trait!.ViewFromPicture = fromPicture;
        extension.Trait.Viewpoint = set;
        Entity camera = game.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = new Vector3(1, 2, 3);
        game.Transforms.Add(camera, in place, Entity.None);
        CameraDescription description = CameraDescription.Of(new CameraProjection());
        game.Direction!.Cameras.Add(camera, in description);
        game.Direction.Show(camera);
        game.RunFrame();

        game.RunFrame();

        Vector3 expected = fromPicture ? game.Direction!.Picture.Position : set;
        extension.Trait.Viewpoint.Should().Be(expected);
        game.Direction!.Picture.Position.Should().NotBe(set);
        extension.Trait.ViewDirection.Length().Should().BeApproximately(fromPicture ? 1 : 0, 1e-4f);
    }

    [Fact]
    public void AnExtensionBuildingOnItFindsItListedBeforeIt()
    {
        CharacterExtension extension = new();
        BuildsOnCharacter kind = new();

        using Game game = Game.Create(CharacterExtensionTestsBuilder.CreateOptions(extension, kind));

        kind.Found.Should().BeSameAs(extension);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnExtensionBuildingOnItIsRefusedWhenItIsNotListedBeforeIt(bool listedAfter)
    {
        GameModule[] modules = [new BuildsOnCharacter()];
        if (listedAfter)
        {
            modules = [new BuildsOnCharacter(), new CharacterExtension()];
        }

        Action create = () => Game.Create(CharacterExtensionTestsBuilder.CreateOptions(modules)).Dispose();

        create.Should().Throw<InvalidOperationException>().WithMessage("The Kind extension builds on the Character extension: list Character before Kind.");
    }

    [Fact]
    public void ReadsTheFilesFeetAndHowItWalks()
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile(extra: "\"style\": { \"preset\": \"Drunk\" },"));
        _builder.Build();
        Entity hero = _builder.Character();

        _builder.Frame(0.1f);

        CharacterRigging rigging = _builder.Rigging(hero)!;
        rigging.Feet.Should().NotBeNull();
        rigging.Feet!.Count.Should().Be(2);
        rigging.Style.Should().BeSameAs(LocomotionStyle.Presets["Drunk"]);
        _builder.Feet(hero).Should().NotBeNull("an animator of a body with feet keeps where they stand");
    }

    [Fact]
    public void AFileWithNeitherFeetNorAStyleHasNoCharacterPart()
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile(feet: ""));
        _builder.Build();
        Entity hero = _builder.Character();

        _builder.Frame(0.1f);

        _builder.Rigging(hero).Should().BeNull();
        _builder.Feet(hero).Should().BeNull();
    }

    [Fact]
    public void TellsOfFeetOnLimbsTheBodyHasNot()
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile(feet: """{ "left": "Leg.Left", "right": "Leg.Back" }"""));
        _builder.Build();
        Entity hero = _builder.Character();

        _builder.Frame(0.1f);

        _builder.Manager.Told().Should().Contain("Feet: no limb Leg.Left or Leg.Back.");
        _builder.Rigging(hero)!.Feet.Should().BeNull();
        _builder.Feet(hero).Should().BeNull();
    }

    [Fact]
    public void FindsTheGroundUnderEachFootAmongTheStillAndMovingBodies()
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile());
        _builder.Build();
        _builder.Floor(0.2f);
        Entity hero = _builder.Character(AnimationManagerTestsBuilder.At(new Vector3(5, 0, 0), Quaternion.Identity));

        _builder.Frame(0.1f);

        FeetState feet = _builder.Feet(hero)!;
        feet.Ground[FeetState.Left].Found.Should().BeTrue();
        feet.Ground[FeetState.Left].Point.Should().BeApproximately(new Vector3(0.1f, 0.2f, 0), 1e-4f, "under the left foot at rest");
        feet.Ground[FeetState.Right].Point.Should().BeApproximately(new Vector3(-0.1f, 0.2f, 0), 1e-4f);
        feet.Ground[FeetState.Right].Normal.Should().BeApproximately(Vector3.UnitY, 1e-4f);
    }

    [Fact]
    public void CastsTheRaysFromTheFloorTheFileNamesBelowTheOrigin()
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile(feet: """{ "left": "Leg.Left", "right": "Leg.Right", "floor": -1 }"""));
        _builder.Build();
        _builder.Floor(0);
        Entity hero = _builder.Character(AnimationManagerTestsBuilder.At(new Vector3(0, 1, 0), Quaternion.Identity));

        _builder.Frame(0.1f);

        FeetState feet = _builder.Feet(hero)!;
        feet.Ground[FeetState.Left].Found.Should().BeTrue("a body placed a metre above its feet finds the ground a metre under its origin");
        feet.Ground[FeetState.Left].Point.Should().BeApproximately(new Vector3(0.1f, -1, 0), 1e-4f);
    }

    [Fact]
    public void LooksThroughBodiesOnTheCharacterLayerForTheGround()
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile());
        _builder.Build();
        _builder.Floor(0);
        Entity hero = _builder.Character();
        Entity capsule = _builder.Manager.Place(new Vector3(0, 0.5f, 0));
        ShapeHandle shape = _builder.Manager.Physics.Shapes.AddBox(new Vector3(0.5f, 0.5f, 0.5f));
        BodyDescription body = BodyDescription.Of(BodyKindType.Kinematic, shape);
        body.Layer = PhysicsLayerType.Character;
        _builder.Manager.Physics.AddBody(capsule, body);

        _builder.Frame(0.1f);

        _builder.Feet(hero)!.Ground[FeetState.Left].Point.Y.Should().BeApproximately(0, 1e-4f, "the box a character walks in is not ground");
    }

    [Fact]
    public void FindsTheGroundUnderEachOfAFourLeggedCharactersFeet()
    {
        string limbs = CharacterExtensionTestsBuilder.HeroLimbs + """
            ,
            "Arm.Right": { "root": "arm_r", "end": "hand_r", "solver": "chain" }
            """;
        string feet = """{ "left": "Leg.Left", "right": "Leg.Right", "frontLeft": "Arm.Left", "frontRight": "Arm.Right" }""";
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile(limbs, feet));
        _builder.Build();
        _builder.Floor(0.2f);
        Entity hero = _builder.Character();

        _builder.Frame(0.1f);

        FeetState found = _builder.Feet(hero)!;
        found.Ground[FeetState.FrontLeft].Found.Should().BeTrue();
        found.Ground[FeetState.FrontRight].Point.Y.Should().BeApproximately(0.2f, 1e-4f);
    }

    [Fact]
    public void LooksForNoGroundForACharacterWithoutFeet()
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile(feet: "{}"));
        _builder.Build();
        _builder.Floor(0);
        Entity hero = _builder.Character();

        _builder.Frame(0.1f);

        _builder.Feet(hero).Should().BeNull("it keeps no feet to stand");
    }

    [Fact]
    public void LooksForNoGroundForACharacterWhoseSetupStandsNoFeet()
    {
        const string Layered = "Layered.slanim";
        string setup = "\"setup\": \"" + Layered + "\",";
        _builder.WithFile(Layered, AnimationManagerTestsBuilder.LayeredSetupJson()).WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile(extra: setup));
        _builder.Build();
        _builder.Floor(0);
        Entity hero = _builder.Character();

        _builder.Frame(0.1f);

        FeetState feet = _builder.Feet(hero)!;
        feet.Ground[FeetState.Left].Found.Should().BeFalse("nothing in its setup stands its feet, so no ray is cast");
        feet.Ground[FeetState.Right].Found.Should().BeFalse();
    }

    [Fact]
    public void LeavesTheGroundUnfoundBeyondTheRaysReach()
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile());
        _builder.Build();
        _builder.Floor(-2);
        Entity hero = _builder.Character();

        _builder.Frame(0.1f);

        _builder.Feet(hero)!.Ground[FeetState.Left].Found.Should().BeFalse();
    }

    [Theory]
    [InlineData(30, false)]
    [InlineData(5, true)]
    public void CastsNoRaysForACharacterFartherThanItsFeetDistanceFromTheViewpoint(float x, bool found)
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile(feet: """{ "left": "Leg.Left", "right": "Leg.Right", "distance": 10 }"""));
        _builder.Build();
        _builder.Floor(0);
        _builder.Trait.Viewpoint = Vector3.Zero;
        Entity hero = _builder.Character(AnimationManagerTestsBuilder.At(new Vector3(x, 0, 0), Quaternion.Identity));

        _builder.Frame(0.1f);

        _builder.Feet(hero)!.Ground[FeetState.Left].Found.Should().Be(found);
        _builder.Feet(hero)!.Off.Should().Be(!found);
    }

    [Fact]
    public void CountsACharacterInTheMiddleOfAPictureTakenFromFarBackAsNear()
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile());
        _builder.Build();
        _builder.Floor(0);
        _builder.Trait.Viewpoint = new Vector3(0, 100, 100);
        _builder.Trait.ViewDirection = Vector3.Normalize(new Vector3(0, -1, -1));
        Entity hero = _builder.Character();
        Entity far = _builder.Character(AnimationManagerTestsBuilder.At(new Vector3(18, 0, -40), Quaternion.Identity));

        _builder.Frame(0.1f);

        _builder.Feet(hero)!.Off.Should().BeFalse("the picture's middle is at its feet");
        _builder.Feet(far)!.Off.Should().BeTrue("the default is 30 metres");
    }

    [Theory]
    [InlineData("""{ "left": "Leg.Left", "right": "Leg.Left" }""", "one limb")]
    [InlineData("""{ "left": "Leg.Left", "right": "Leg.Right", "frontLeft": "Leg.Left", "frontRight": "Leg.Right" }""", "one of the other legs")]
    public void TellsOfTwoFeetOnOneLeg(string feet, string told)
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile(feet: feet));
        _builder.Build();
        Entity hero = _builder.Character();

        _builder.Frame(0.1f);

        string.Join(' ', _builder.Animation.Animators.GetRig(hero)!.Problems).Should().Contain(told);
    }

    [Fact]
    public void StandsTheFeetAtAnyDistanceWhenTheirsIsNone()
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile(feet: """{ "left": "Leg.Left", "right": "Leg.Right", "distance": 0 }"""));
        _builder.Build();
        _builder.Floor(0);
        _builder.Trait.Viewpoint = new Vector3(500, 0, 0);
        Entity hero = _builder.Character();

        _builder.Frame(0.1f);

        _builder.Feet(hero)!.Ground[FeetState.Left].Found.Should().BeTrue();
    }

    [Fact]
    public void AContentCheckReadsACharacterNoSceneNames()
    {
        GameOptions options = CharacterExtensionTestsBuilder.CreateOptions(new CharacterExtension());
        MemoryFileSource files = new MemoryFileSource("content");
        files.Add("Lost.slcharacter", "{ \"nobodyReads\": 1 }");
        options.Engine.Resources.Sources = new IFileSource[] { files };
        using Game game = Game.Create(options);

        ContentCheck.Run(game).Should().Be(1);
    }

    [Fact]
    public void FindsNoGroundWithoutPhysics()
    {
        _builder.WithFile(Hero, CharacterExtensionTestsBuilder.HeroFile()).WithoutPhysics();
        _builder.Build();
        _builder.Floor(0);
        Entity hero = _builder.Character();

        _builder.Frame(0.1f);

        _builder.Feet(hero)!.Ground[FeetState.Left].Found.Should().BeFalse("the ground is left as the game sets it");
    }

    /// <summary>An extension that builds on Character, as Biped, Quadruped and Volant do.</summary>
    private sealed class BuildsOnCharacter : GameModule
    {
        public CharacterExtension? Found;

        public override string Name => "Kind";

        public override void Load(Game game)
        {
            Found = CharacterExtension.Require(game, Name);
        }
    }
}
