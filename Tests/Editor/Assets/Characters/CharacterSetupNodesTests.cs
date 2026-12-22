using Straylight.Editor.Assets.Characters;
using Straylight.Editor.Core.Characters;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Styles;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

namespace Straylight.Editor.Assets.Tests.Characters;

public sealed class CharacterSetupNodesTests : IDisposable
{
    private static readonly CharacterTrait Trait = new CharacterTrait(null);

    private const string Hero = "Characters/Hero.slcharacter";

    private readonly CharacterDocumentTestsBuilder _builder = new();

    [Fact]
    public void EachSectionNamesTheSetupsNodesThatReadIt()
    {
        CharacterSetupNodes nodes = _builder.WithHumanoidAndHero().OpenTool(Hero).Nodes;

        nodes.Show([
            new LimbIkNode { Id = "Paw", Limb = "Arm.Right" },
            new LocomotionStyleNode(Trait) { Id = "Style" },
            new LookNode { Id = "Look" },
            new JiggleNode { Id = "Tail", Chain = "Tail" },
            new OutputNode { Id = "Output" },
        ]);

        nodes.Limbs.Links.Select(static link => link.Id).Should().Equal("Paw", "Style");
        nodes.Look.Links.Select(static link => link.Id).Should().Equal("Look");
        nodes.Feet.Links.Should().BeEmpty();
        nodes.Chains.Links.Select(static link => link.Id).Should().Equal("Tail");
        nodes.Impulses.Links.Should().BeEmpty();
        nodes.Look.IsUnused.Should().BeFalse();
        nodes.Feet.IsUnused.Should().BeTrue();
        nodes.Impulses.IsUnused.Should().BeTrue();
    }

    [Fact]
    public void WithoutASetupNoSectionIsUnused()
    {
        CharacterSetupNodes nodes = _builder.WithHumanoidAndHero().OpenTool(Hero).Nodes;
        bool before = nodes.Feet.IsUnused;
        nodes.Show([new LookNode { Id = "Look" }]);

        nodes.Clear();

        before.Should().BeFalse("a character opened without its setup has no nodes to read its sections");
        nodes.HasSetup.Should().BeFalse();
        nodes.Feet.IsUnused.Should().BeFalse();
        nodes.Look.Links.Should().BeEmpty();
    }

    [Fact]
    public void ANodesNameTellsWhichNodeWasChosen()
    {
        CharacterSetupNodes nodes = _builder.WithHumanoidAndHero().OpenTool(Hero).Nodes;
        nodes.Show([new LookNode { Id = "Look" }]);
        string? chosen = null;
        nodes.Chosen += id => chosen = id;

        nodes.Look.ChooseCommand.Execute(nodes.Look.Links[0]);

        chosen.Should().Be("Look");
    }

    [Fact]
    public void AddingASectionsNodeNamesTheChosenLimbOrChain()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        tool.Ik.AddLimbCommand.Execute(null);
        tool.Jiggle.AddChainCommand.Execute(null);
        CharacterSetupNodes nodes = tool.Nodes;
        nodes.Show([]);
        List<(string Type, GraphNode Node)> added = [];
        nodes.Adding += (type, set) =>
        {
            GraphNode node = type == "limbIk" ? new LimbIkNode() : new JiggleNode();
            set?.Invoke(node);
            added.Add((type, node));
        };

        nodes.Limbs.AddCommand.Execute(null);
        nodes.Chains.AddCommand.Execute(null);

        added.Select(static add => add.Type).Should().Equal("limbIk", "jiggle");
        ((LimbIkNode)added[0].Node).Limb.Should().Be("Limb");
        ((JiggleNode)added[1].Node).Chain.Should().Be("Chain");
    }

    [Fact]
    public void FindsWhatANodeNamesThatTheCharacterHasNot()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        tool.Ik.AddLimbCommand.Execute(null);
        CharacterFile file = tool.Document.File;

        CharacterSetupNodes.FindMissing(new LimbIkNode { Limb = "Limb" }, file).Should().BeEmpty();
        CharacterSetupNodes.FindMissing(new LimbIkNode { Limb = "Arm.Right" }, file).Should().Be("No limb Arm.Right");
        CharacterSetupNodes.FindMissing(new LimbIkNode(), file).Should().Be("No limb");
        CharacterSetupNodes.FindMissing(new LocomotionStyleNode(Trait), file).Should().Be("No limb Arm.Left");
        CharacterSetupNodes.FindMissing(new JiggleNode { Chain = "Tail" }, file).Should().Be("No chain Tail");
        CharacterSetupNodes.FindMissing(new FeetNode(Trait), file).Should().Be("No feet");
        CharacterSetupNodes.FindMissing(new ImpulseNode(), file).Should().Be("No impulses");
        CharacterSetupNodes.FindMissing(new LookNode(), file).Should().BeEmpty();
    }

    [Fact]
    public void ASectionsNodeNamingWhatTheCharacterHasNotIsMarked()
    {
        CharacterSetupNodes nodes = _builder.WithHumanoidAndHero().OpenTool(Hero).Nodes;

        nodes.Show([new JiggleNode { Id = "Tail", Chain = "Tail" }]);

        nodes.Chains.Links[0].Problem.Should().Be("No chain Tail");
        nodes.Chains.Links[0].HasProblem.Should().BeTrue();
    }

    [Fact]
    public void ANodesLightIsItsSectionAndTheLimbsOrChainsItNames()
    {
        CharacterSetupNodes.FindLight(new LimbIkNode { Limb = "Arm.Right" }).Should().Be(new CharacterLight(CharacterSetupSection.Limbs, ["Arm.Right"]));
        CharacterSetupNodes.FindLight(new LocomotionStyleNode(Trait)).Should().Be(new CharacterLight(CharacterSetupSection.Limbs, ["Arm.Left", "Arm.Right"]));
        CharacterSetupNodes.FindLight(new JiggleNode { Chain = "Tail" }).Should().Be(new CharacterLight(CharacterSetupSection.Chains, ["Tail"]));
        CharacterSetupNodes.FindLight(new LookNode()).Should().Be(new CharacterLight(CharacterSetupSection.Look, []));
        CharacterSetupNodes.FindLight(new OutputNode()).Should().BeNull();
    }

    [Fact]
    public void LightingALimbLightsItsSectionTheNodesNamingItAndNoOthers()
    {
        CharacterSetupNodes nodes = _builder.WithHumanoidAndHero().OpenTool(Hero).Nodes;
        LimbIkNode paw = new() { Id = "Paw", Limb = "Arm.Right" };
        LimbIkNode hand = new() { Id = "Hand", Limb = "Arm.Left" };
        LookNode look = new() { Id = "Look" };
        nodes.Show([paw, hand, look]);
        int told = 0;
        nodes.LitChanged += () => told++;

        nodes.Light(new CharacterLight(CharacterSetupSection.Limbs, ["Arm.Right"]));

        told.Should().Be(1);
        nodes.Limbs.IsLit.Should().BeTrue();
        nodes.Look.IsLit.Should().BeFalse();
        nodes.Limbs.Links.Select(static link => link.IsLit).Should().Equal(true, false);
        nodes.IsLit(paw).Should().BeTrue();
        nodes.IsLit(hand).Should().BeFalse();
        nodes.IsLit(look).Should().BeFalse();
    }

    [Fact]
    public void LightingAWholeSectionLightsEveryNodeReadingIt()
    {
        CharacterSetupNodes nodes = _builder.WithHumanoidAndHero().OpenTool(Hero).Nodes;
        LimbIkNode paw = new() { Id = "Paw", Limb = "Arm.Right" };
        LocomotionStyleNode style = new LocomotionStyleNode(Trait) { Id = "Style" };
        nodes.Show([paw, style]);

        nodes.Light(new CharacterLight(CharacterSetupSection.Limbs, []));

        nodes.IsLit(paw).Should().BeTrue();
        nodes.IsLit(style).Should().BeTrue();
        nodes.Limbs.Links.Should().OnlyContain(static link => link.IsLit);
    }

    [Fact]
    public void LightingTheSameAgainTellsNothingAndNoneTakesTheLightAway()
    {
        CharacterSetupNodes nodes = _builder.WithHumanoidAndHero().OpenTool(Hero).Nodes;
        LookNode look = new() { Id = "Look" };
        nodes.Show([look]);
        nodes.Light(new CharacterLight(CharacterSetupSection.Look, []));
        int told = 0;
        nodes.LitChanged += () => told++;

        nodes.Light(new CharacterLight(CharacterSetupSection.Look, []));
        nodes.Light(null);

        told.Should().Be(1);
        nodes.Lit.Should().BeNull();
        nodes.Look.IsLit.Should().BeFalse();
        nodes.IsLit(look).Should().BeFalse();
    }

    public void Dispose() => _builder.Dispose();
}
