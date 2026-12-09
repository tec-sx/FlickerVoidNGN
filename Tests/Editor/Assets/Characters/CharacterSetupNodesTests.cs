using FlickerVoid.Editor.Assets.Characters;
using FlickerVoid.Engine.Animation.Characters;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Graphs.Nodes;

namespace FlickerVoid.Editor.Assets.Tests.Characters;

public sealed class CharacterSetupNodesTests : IDisposable
{
    private const string Hero = "Characters/Hero.fvcharacter";

    private readonly CharacterDocumentTestsBuilder _builder = new();

    [Fact]
    public void EachSectionNamesTheSetupsNodesThatReadIt()
    {
        CharacterSetupNodes nodes = _builder.WithHumanoidAndHero().OpenTool(Hero).Nodes;

        nodes.Show([
            new LimbIkNode { Id = "Paw", Limb = "Arm.Right" },
            new LocomotionStyleNode { Id = "Style" },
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
        CharacterSetupNodes.FindMissing(new LocomotionStyleNode(), file).Should().Be("No limb Arm.Left");
        CharacterSetupNodes.FindMissing(new JiggleNode { Chain = "Tail" }, file).Should().Be("No chain Tail");
        CharacterSetupNodes.FindMissing(new FeetNode(), file).Should().Be("No feet");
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

    public void Dispose() => _builder.Dispose();
}
