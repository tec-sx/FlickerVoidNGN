using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Flows;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Menus;

namespace Straylight.Editor.Core.Tests.Flows;

public sealed class FlowGraphViewModelTests
{
    private const string Graph = """
        {
          "nodes": [
            { "id": "start", "type": "start", "x": 0, "y": 0 },
            { "id": "branch", "type": "branch", "x": 240, "y": 20, "condition": { "type": "fact", "fact": "Bell.Rung" } },
            { "id": "end", "type": "end", "x": 480, "y": 0 }
          ],
          "links": [ { "from": "start", "to": "branch" }, { "from": "branch", "output": "true", "to": "end" } ]
        }
        """;

    private const string Unplaced = """
        {
          "nodes": [ { "id": "start", "type": "start" }, { "id": "later", "type": "wait", "seconds": 4 }, { "id": "end", "type": "end" } ],
          "links": [ { "from": "start", "to": "later" }, { "from": "later", "to": "end" } ]
        }
        """;

    private readonly FlowGraphViewModelTestsBuilder _builder = new FlowGraphViewModelTestsBuilder();

    [Fact]
    public void ShowsTheNodesAndWiresOfTheGraph()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);

        canvas.Nodes.Select(node => node.Title).Should().Equal("Start", "Branch", "End");
        canvas.Nodes[0].Inputs.Should().BeEmpty();
        canvas.Nodes[1].Outputs.Select(pin => pin.Name).Should().Equal("true", "false");
        canvas.Nodes[2].Outputs.Should().BeEmpty();
        canvas.Links.Should().HaveCount(2);
        canvas.Links[1].Output.Name.Should().Be("true");
        canvas.NodeChoices.Should().Equal("start", "end", "wait", "waitFor", "branch", "applyEffects", "ring");
    }

    [Fact]
    public void FindsAnOutputWrittenByItsNumber()
    {
        string numbered = Graph.Replace("\"output\": \"true\"", "\"output\": 1");

        FlowGraphViewModel canvas = _builder.Build(numbered);

        canvas.Links[1].Output.Name.Should().Be("false");
    }

    [Fact]
    public void KeepsALinkToAMissingNodeInTheFileWithoutDrawingIt()
    {
        string broken = Graph.Replace("\"to\": \"end\"", "\"to\": \"gone\"");

        FlowGraphViewModel canvas = _builder.Build(broken);

        canvas.Links.Should().ContainSingle();
        _builder.File["links"]!.AsArray().Should().HaveCount(2);
    }

    [Fact]
    public void OffersTheRootsKindsUnderFlowAndTheGamesUnderGame()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);

        IReadOnlyList<MenuChoice> choices = canvas.GetAddChoices(10, 20);

        choices.Where(choice => choice.Group == "Flow").Select(choice => choice.Name).Should().Contain(new string[] { "Start", "Branch", "Apply Effects" });
        choices.Where(choice => choice.Group == "Game").Select(choice => choice.Name).Should().Equal("Ring");
    }

    [Fact]
    public void AddsTheChosenNodeWhereTheMenuOpened()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);

        canvas.GetAddChoices(10, 20).First(choice => choice.Name == "Ring").Run();

        FlowNodeViewModel added = canvas.Nodes[canvas.Nodes.Count - 1];
        added.Node["type"]!.GetValue<string>().Should().Be("ring");
        added.X.Should().Be(10);
        added.Y.Should().Be(20);
    }

    [Fact]
    public void WiresANodeAddedFromAnOutputToItsInput()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowPinViewModel falseOutput = canvas.Nodes[1].Outputs[1];

        canvas.GetAddChoices(600, 100, falseOutput).First(choice => choice.Name == "End").Run();

        FlowLinkViewModel link = canvas.Links[canvas.Links.Count - 1];
        link.Output.Should().Be(falseOutput);
        link.Input.Node.Should().Be(canvas.Nodes[canvas.Nodes.Count - 1]);
        link.Link["output"]!.GetValue<string>().Should().Be("false");
    }

    [Fact]
    public void WiresANodeAddedFromAnInputToItsFirstOutput()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowPinViewModel endInput = canvas.Nodes[2].Inputs[0];

        canvas.GetAddChoices(300, 200, endInput).First(choice => choice.Name == "Branch").Run();

        FlowLinkViewModel link = canvas.Links[canvas.Links.Count - 1];
        link.Input.Should().Be(endInput);
        link.Output.Node.Should().Be(canvas.Nodes[canvas.Nodes.Count - 1]);
        link.Output.Name.Should().Be("true");
    }

    [Fact]
    public void OffersOnlyNodesThatCanBeWiredToTheDraggedPin()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowPinViewModel startOutput = canvas.Nodes[0].Outputs[0];

        IReadOnlyList<MenuChoice> choices = canvas.GetAddChoices(0, 0, startOutput);

        choices.Select(choice => choice.Name).Should().NotContain("Start").And.Contain("End");
    }

    [Fact]
    public void SnapsADroppedWireToTheNearestFittingPinOfTheNodeUnderIt()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowPinViewModel startOutput = canvas.Nodes[0].Outputs[0];
        FlowNodeViewModel branch = canvas.Nodes[1];

        FlowPinViewModel? target = canvas.FindDropTarget(branch.X + 150, branch.Y + 60, startOutput);

        target.Should().Be(branch.Inputs[0]);
    }

    [Fact]
    public void NeverSnapsAWireToItsOwnNodeOrAPinOfTheSameSide()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowPinViewModel branchTrue = canvas.Nodes[1].Outputs[0];
        FlowNodeViewModel branch = canvas.Nodes[1];
        FlowPinViewModel startOutput = canvas.Nodes[0].Outputs[0];

        FlowPinViewModel? own = canvas.FindDropTarget(branch.X + 90, branch.Y + 60, branchTrue);
        FlowPinViewModel? sameSide = canvas.FindDropTarget(startOutput.Point.X, startOutput.Point.Y, branchTrue);

        own.Should().BeNull();
        sameSide.Should().BeNull();
    }

    [Fact]
    public void FramesTheSelectedNode()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowNodeViewModel end = canvas.Nodes[2];

        canvas.Select(end);
        canvas.FrameSelected(1000, 600);
        FlowPoint middle = canvas.View.ToScreen(end.X + (FlowNodeViewModel.Width / 2), end.Y + (end.Height / 2));

        middle.X.Should().BeApproximately(500, 1e-6);
        middle.Y.Should().BeApproximately(300, 1e-6);
    }

    [Fact]
    public void PlacesPinsOnTheSidesOfTheirNode()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowNodeViewModel branch = canvas.Nodes[1];

        FlowPoint input = branch.Inputs[0].Point;
        FlowPoint falseOutput = branch.Outputs[1].Point;

        input.X.Should().Be(240);
        falseOutput.X.Should().Be(240 + FlowNodeViewModel.Width);
        falseOutput.Y.Should().BeGreaterThan(branch.Outputs[0].Point.Y);
    }

    [Fact]
    public void ANewNodeStartsWithTheFieldsItsKindNamesSoTheyShowToFill()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);

        FlowNodeViewModel added = canvas.AddNode("wait", 100, 200);

        added.Node["seconds"]!.GetValue<double>().Should().Be(1);
        added.Node["type"]!.GetValue<string>().Should().Be("wait");
        canvas.SelectedFields.Should().Contain(static field => field.Label == "Seconds");
    }

    [Fact]
    public void AddsANodeWithAFreeIdToTheFile()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);

        FlowNodeViewModel added = canvas.AddNode("branch", 100, 200);

        added.Id.Should().Be("branch2");
        added.X.Should().Be(100);
        _builder.File["nodes"]!.AsArray().Should().Contain(added.Node);
        added.Node["x"]!.GetValue<double>().Should().Be(100);
        canvas.Selected.Should().Be(added);
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void WiresAnOutputToOneInputOnly()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowNodeViewModel end = canvas.Nodes[2];
        FlowNodeViewModel other = canvas.AddNode("end", 480, 200);
        FlowPinViewModel trueOutput = canvas.Nodes[1].Outputs[0];

        bool connected = canvas.Connect(other.Inputs[0], trueOutput);

        connected.Should().BeTrue();
        JsonArray links = _builder.File["links"]!.AsArray();
        links.Should().HaveCount(2);
        links[1]!["from"]!.GetValue<string>().Should().Be("branch");
        links[1]!["output"]!.GetValue<string>().Should().Be("true");
        links[1]!["to"]!.GetValue<string>().Should().Be("end2");
        canvas.Links.Should().NotContain(wire => wire.Input.Node == end);
    }

    [Fact]
    public void WritesNoOutputForANodeWithOne()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowNodeViewModel ring = canvas.AddNode("ring", 0, 300);

        canvas.Connect(canvas.Nodes[0].Outputs[0], ring.Inputs[0]);

        JsonArray links = _builder.File["links"]!.AsArray();
        JsonObject written = links[links.Count - 1]!.AsObject();
        written.ContainsKey("output").Should().BeFalse();
        written["to"]!.GetValue<string>().Should().Be("ring");
    }

    [Fact]
    public void RefusesToWireTwoInputsOrANodeToItself()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowNodeViewModel branch = canvas.Nodes[1];

        bool inputs = canvas.Connect(branch.Inputs[0], canvas.Nodes[2].Inputs[0]);
        bool itself = canvas.Connect(branch.Outputs[1], branch.Inputs[0]);

        inputs.Should().BeFalse();
        itself.Should().BeFalse();
        _builder.Edits.Should().Be(0);
    }

    [Fact]
    public void RemovesANodeWithItsWires()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowNodeViewModel branch = canvas.Nodes[1];
        canvas.Select(branch);

        canvas.RemoveSelected();

        canvas.Nodes.Should().HaveCount(2);
        canvas.Links.Should().BeEmpty();
        _builder.File["links"]!.AsArray().Should().BeEmpty();
        _builder.File["nodes"]!.AsArray().Should().HaveCount(2);
        canvas.Selected.Should().BeNull();
    }

    [Fact]
    public void DisconnectsAPin()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);

        canvas.Disconnect(canvas.Nodes[1].Inputs[0]);

        JsonArray links = _builder.File["links"]!.AsArray();
        links.Should().ContainSingle();
        links[0]!["from"]!.GetValue<string>().Should().Be("branch");
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void MovingANodeWritesItsPlaceAndMovesItsWires()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        FlowLinkViewModel wire = canvas.Links[0];

        canvas.MoveNode(canvas.Nodes[1], 300.04, 50);

        _builder.File["nodes"]![1]!["x"]!.GetValue<double>().Should().Be(300);
        wire.End.X.Should().Be(300);
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void LaysOutAGraphWrittenByHandFromLeftToRight()
    {
        FlowGraphViewModel canvas = _builder.Build(Unplaced);

        canvas.Nodes[1].X.Should().BeGreaterThan(canvas.Nodes[0].X);
        canvas.Nodes[2].X.Should().BeGreaterThan(canvas.Nodes[1].X);
        _builder.File["nodes"]![0]!.AsObject().ContainsKey("x").Should().BeFalse("a place is written only when a node is moved");
    }

    [Fact]
    public void EditsTheSelectedNodesValuesButNotItsPlace()
    {
        FlowGraphViewModel canvas = _builder.Build(Unplaced);
        FlowNodeViewModel later = canvas.Nodes[1];

        canvas.Select(later);
        NumberFieldViewModel seconds = canvas.SelectedFields.Single().Should().BeOfType<NumberFieldViewModel>().Subject;
        seconds.Value = 2.5;

        seconds.Label.Should().Be("Seconds");
        later.IsSelected.Should().BeTrue();
        _builder.File["nodes"]![1]!["seconds"]!.GetValue<double>().Should().Be(2.5);
        later.Description.Should().Contain("2.5");
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void GivesANestedValueAFieldOfItsOwn()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);

        canvas.Select(canvas.Nodes[1]);

        canvas.SelectedFields.Select(field => field.Label).Should().Equal("Condition");
        canvas.SelectedFields[0].Should().BeOfType<ObjectFieldViewModel>();
    }

    private const string Effects = """
        {
          "nodes": [
            { "id": "start", "type": "start" },
            { "id": "ring", "type": "applyEffects", "effects": [
              { "type": "setFact", "fact": "Bell.Rung", "value": true },
              { "type": "shakeCamera", "strength": 0.3, "seconds": 0.8 } ] }
          ],
          "links": [ { "from": "start", "to": "ring" } ]
        }
        """;

    [Fact]
    public void ShowsAListOfEffectsAsAFieldPerEffectNamedByItsType()
    {
        FlowGraphViewModel canvas = _builder.Build(Effects);

        canvas.Select(canvas.Nodes[1]);

        JsonListFieldViewModel list = canvas.SelectedFields.Single().Should().BeOfType<JsonListFieldViewModel>().Subject;
        list.Label.Should().Be("Effects");
        list.Items.Select(item => item.Label).Should().Equal("Set Fact", "Shake Camera");
        ObjectFieldViewModel shake = list.Items[1].Should().BeOfType<ObjectFieldViewModel>().Subject;
        shake.Fields.Select(field => field.Label).Should().Equal("Type", "Strength", "Seconds");
    }

    [Fact]
    public void EditsAValueInsideAListOfEffects()
    {
        FlowGraphViewModel canvas = _builder.Build(Effects);
        canvas.Select(canvas.Nodes[1]);
        JsonListFieldViewModel list = (JsonListFieldViewModel)canvas.SelectedFields[0];
        ObjectFieldViewModel shake = (ObjectFieldViewModel)list.Items[1];
        NumberFieldViewModel strength = (NumberFieldViewModel)shake.Fields[1];

        strength.Value = 0.5;

        _builder.File["nodes"]![1]!["effects"]![1]!["strength"]!.GetValue<double>().Should().Be(0.5);
        _builder.File["nodes"]![1]!["effects"]![0]!["fact"]!.GetValue<string>().Should().Be("Bell.Rung");
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void AddsAnEffectAsACopyOfTheLastAndRemovesOne()
    {
        FlowGraphViewModel canvas = _builder.Build(Effects);
        canvas.Select(canvas.Nodes[1]);
        JsonListFieldViewModel list = (JsonListFieldViewModel)canvas.SelectedFields[0];

        list.Add();
        list.Remove(list.Items[0]);

        JsonArray effects = _builder.File["nodes"]![1]!["effects"]!.AsArray();
        effects.Select(effect => effect!["type"]!.GetValue<string>()).Should().Equal("shakeCamera", "shakeCamera");
        list.Items.Should().HaveCount(2);
    }

    [Fact]
    public void EachNodeHasAKindAndAnIconAndOnlyNodesWithValuesHaveABody()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);

        canvas.Nodes.Select(node => node.Kind).Should().Equal("Start", "Condition", "Finish");
        canvas.Nodes.Select(node => node.Icon).Should().Equal("Play", "Branch", "Stop");
        canvas.Nodes[0].BodyHeight.Should().Be(0);
        canvas.Nodes[1].BodyHeight.Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData("switchCamera", "Camera", "Camera")]
    [InlineData("wait", "Condition", "Clock")]
    [InlineData("applyEffects", "Effect", "Effects")]
    [InlineData("somethingNew", "Effect", "Effects")]
    public void GroupsNodeKindsByWhatTheyDo(string type, string kind, string icon)
    {
        FlowNodeLook look = FlowNodeLook.For(type);

        look.Kind.Should().Be(kind);
        look.Icon.Should().Be(icon);
    }

    [Fact]
    public void RevealingANodeSelectsItAndAsksForItToBeFramed()
    {
        FlowGraphViewModel canvas = _builder.Build(Graph);
        int asked = 0;
        canvas.RevealRequested += () => asked++;

        canvas.Reveal(canvas.Nodes[2]);

        canvas.Selected.Should().Be(canvas.Nodes[2]);
        asked.Should().Be(1);
    }
}
