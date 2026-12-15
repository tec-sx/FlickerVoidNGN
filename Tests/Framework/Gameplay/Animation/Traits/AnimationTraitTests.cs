using System;
using System.IO;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Characters;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests.Procedural;
using Straylight.Framework.Gameplay.Animation.Traits;

namespace Straylight.Framework.Gameplay.Animation.Tests.Traits;

public sealed class AnimationTraitTests : IDisposable
{
    private readonly AnimationTraitTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void RegisteringATraitGivesItTheNextSlot()
    {
        AnimationTypes types = new();
        SwayTrait first = new();
        OtherTrait second = new();

        types.RegisterTrait(first);
        types.RegisterTrait(second);

        first.Slot.Should().Be(0);
        second.Slot.Should().Be(1);
        types.Traits.Should().Equal(first, second);
        types.FindTrait("Other").Should().BeSameAs(second);
    }

    [Fact]
    public void RegisteringTwoTraitsOfOneNameIsRefused()
    {
        AnimationTypes types = new();
        types.RegisterTrait(new SwayTrait());

        Action again = () => types.RegisterTrait(new SwayTrait());

        again.Should().Throw<InvalidOperationException>().WithMessage("*Sway*twice*");
    }

    [Fact]
    public void ACharacterFileGivesEachTraitItsOwnBlocks()
    {
        AnimationTypes types = new();
        SwayTrait sway = new();
        types.RegisterTrait(sway);

        CharacterFile swaying = AnimationTraitTestsBuilder.ReadCharacter("""{ "skeleton": "Body.slskeleton", "sway": { "joint": "hand_r", "amount": 0.5 } }""", types);
        CharacterFile still = AnimationTraitTestsBuilder.ReadCharacter("""{ "skeleton": "Body.slskeleton" }""", types);

        SwayFile part = swaying.GetTrait(sway.Slot).Should().BeOfType<SwayFile>().Subject;
        part.Joint.Should().Be("hand_r");
        part.Amount.Should().Be(0.5f);
        still.GetTrait(sway.Slot).Should().BeNull("the file has no sway block");
        swaying.Skeleton.Should().Be("Body.slskeleton", "the file's own blocks read as before");
    }

    [Fact]
    public void ATraitReadsItsBlocksLaidOverThoseOfTheFileItExtends()
    {
        _builder.Manager.WithFile("Base.slcharacter", """{ "skeleton": "Body.slskeleton", "sway": { "joint": "hand_l", "amount": 0.5 } }""");
        _builder.Manager.WithFile("Child.slcharacter", """{ "extends": "Base.slcharacter", "sway": { "amount": 0.8 } }""");
        AnimationManager animation = _builder.Build();

        CharacterFile? child = animation.Library.FindCharacter("Child.slcharacter");

        SwayFile part = child!.GetTrait(_builder.Sway.Slot).Should().BeOfType<SwayFile>().Subject;
        part.Joint.Should().Be("hand_l");
        part.Amount.Should().Be(0.8f);
    }

    [Fact]
    public void TheRigGivesEachTraitWhatItFoundOnTheBody()
    {
        ProceduralNodeTestsBuilder procedural = new();
        SwayTrait sway = new();
        AnimationTypes types = new();
        types.RegisterTrait(sway);
        procedural.Character.SetTrait(sway.Slot, new SwayFile { Joint = "hand_l", Amount = 0.25f });

        CharacterRig rig = CharacterRig.Build(procedural.Character, procedural.Body, types.Traits);

        SwayRig found = rig.GetTrait(sway.Slot).Should().BeOfType<SwayRig>().Subject;
        found.Joint.Should().Be(procedural.Joint("hand_l"));
        found.Amount.Should().Be(0.25f);
        rig.GetTrait(sway.Slot + 1).Should().BeNull("no trait has that slot");
    }

    [Fact]
    public void WhatATraitDoesNotFindOnTheBodyIsOneOfTheRigsProblems()
    {
        ProceduralNodeTestsBuilder procedural = new();
        SwayTrait sway = new();
        AnimationTypes types = new();
        types.RegisterTrait(sway);
        procedural.Character.SetTrait(sway.Slot, new SwayFile { Joint = "tail" });

        CharacterRig rig = CharacterRig.Build(procedural.Character, procedural.Body, types.Traits);

        rig.GetTrait(sway.Slot).Should().BeNull();
        rig.Problems.Should().Contain("Sway: no joint tail.");
    }

    [Fact]
    public void ATraitWithoutItsBlocksInTheFileBuildsNothing()
    {
        ProceduralNodeTestsBuilder procedural = new();
        SwayTrait sway = new();
        AnimationTypes types = new();
        types.RegisterTrait(sway);

        CharacterRig rig = CharacterRig.Build(procedural.Character, procedural.Body, types.Traits);

        rig.GetTrait(sway.Slot).Should().BeNull();
        sway.Built.Should().Be(0);
    }

    [Fact]
    public void EveryAnimatorOfAFileSharesItsRigsPartAndKeepsItsOwnObject()
    {
        _builder.WithHero(AnimationTraitTestsBuilder.Swaying);
        _builder.Build();
        Entity first = _builder.Character();
        Entity second = _builder.Character();

        _builder.Frame(0.1f);

        _builder.RigPart(first).Should().BeOfType<SwayRig>().And.BeSameAs(_builder.RigPart(second));
        _builder.Sway.Built.Should().Be(1, "the rig is found once for the file on the body");
        _builder.State(first).Should().NotBeNull().And.NotBeSameAs(_builder.State(second));
    }

    [Fact]
    public void ATraitIsPreparedEachFrameBeforeItsActorIsPosedOnTheWorkers()
    {
        _builder.WithHero(AnimationTraitTestsBuilder.Swaying).WithWorkers(2);
        _builder.Build();
        Entity[] heroes = [_builder.Character(), _builder.Character(), _builder.Character()];

        _builder.Frame(0.1f, 3);

        foreach (Entity hero in heroes)
        {
            SwayState state = _builder.State(hero)!;
            state.Prepares.Should().Be(3);
            state.Posed.Should().Be(3);
            state.Seen.Should().Be(3, "the node sees what the trait prepared for the same frame");
        }
    }

    [Fact]
    public void ATraitIsNotPreparedForAnActorWhoseGraphHasNoNodeThatNeedsIt()
    {
        _builder.WithHero(AnimationTraitTestsBuilder.Still);
        _builder.Build();
        Entity hero = _builder.Character();

        _builder.Frame(0.1f, 2);

        _builder.State(hero)!.Prepares.Should().Be(0);
    }

    [Fact]
    public void ATraitIsNotPreparedBeyondTheFarthestLevelOfDetailItsNodesRunAt()
    {
        _builder.WithHero(AnimationTraitTestsBuilder.Swaying).WithSwayNode("\"farthestLod\": 1");
        AnimationManager animation = _builder.Build();
        Entity near = _builder.Character();
        Entity far = _builder.Character();
        animation.Animators.SetLod(near, 1);
        animation.Animators.SetLod(far, 2);

        _builder.Frame(0.1f, 2);

        _builder.State(near)!.Prepares.Should().Be(2);
        _builder.State(near)!.PreparedLod.Should().Be(1);
        _builder.State(far)!.Prepares.Should().Be(0, "its sway node does not run at its level of detail");
    }

    [Fact]
    public void ATraitIsNotPreparedOffScreenWhenEachOfItsNodesSkipsOffScreen()
    {
        _builder.WithHero(AnimationTraitTestsBuilder.Swaying).WithSwayNode("\"skipOffScreen\": true");
        AnimationManager animation = _builder.Build();
        Entity seen = _builder.Character();
        Entity hidden = _builder.Character();
        animation.Animators.SetOnScreen(hidden, false);

        _builder.Frame(0.1f, 2);

        _builder.State(seen)!.Prepares.Should().Be(2);
        _builder.State(hidden)!.Prepares.Should().Be(0);
    }

    [Fact]
    public void ATraitIsNotPreparedWhileItsActorsPoseHoldsStill()
    {
        _builder.WithHero(AnimationTraitTestsBuilder.Swaying);
        _builder.Build();
        Entity hero = _builder.Character();
        _builder.Frame(0.1f);

        _builder.Frame(0, 2);

        _builder.State(hero)!.Prepares.Should().Be(1, "a frame of no time holds the pose");
    }

    [Fact]
    public void AnActorWithoutACharacterFileHasNoTraits()
    {
        _builder.Build();
        Entity body = _builder.Character(file: false);

        _builder.Frame(0.1f);

        _builder.State(body).Should().BeNull();
    }

    [Fact]
    public void AnActorWhoseFileHasNoneOfATraitsBlocksKeepsNothingOfIt()
    {
        _builder.WithHero(AnimationTraitTestsBuilder.Swaying, block: "");
        _builder.Build();
        Entity hero = _builder.Character();

        _builder.Frame(0.1f);

        _builder.RigPart(hero).Should().BeNull();
        _builder.State(hero).Should().BeNull();
    }

    [Fact]
    public void ASetupWithANodeNeedingATraitNeverRegisteredIsRefused()
    {
        ProceduralNodeTestsBuilder procedural = new ProceduralNodeTestsBuilder().With(new SwayNode(new SwayTrait()));

        Action compile = () => procedural.BuildInstance();

        compile.Should().Throw<InvalidDataException>().WithMessage("*Sway*registered*");
    }

    private sealed class OtherTrait : AnimationTrait
    {
        public OtherTrait()
            : base("Other")
        {
        }

        public override object? Read(System.Text.Json.JsonElement data, AnimationReader reader) => null;

        public override object? Build(object part, CharacterRig rig) => null;
    }
}
