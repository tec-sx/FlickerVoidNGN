using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Flow.Nodes;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Flow.Tests.Graphs;

public sealed class FlowGraphsTests : IDisposable
{
    private const string Cellar = """
        {
          "$schema": "../.schemas/flow.schema.json",
          // Opens the cellar once the player has the key.
          "nodes": [
            { "$type": "start", "id": "start", "x": 0, "y": 0 },
            { "$type": "waitForConditions", "id": "wait", "x": 200, "conditions": { "conditions": [ { "$type": "fact", "fact": "Item.Key.Cellar" } ] } },
            { "$type": "finish", "id": "end", "x": 400 },
          ],
          "links": [ { "from": "start", "to": "wait" }, { "from": "wait", "to": "end" } ],
        }
        """;

    private readonly FlowGraphsTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void LoadsAGraphFileWithItsNodesAndConditions()
    {
        FlowGraphs graphs = _builder.WithFile("Quests/Cellar.fvflow", Cellar).Build();

        FlowGraph graph = graphs.Load("Quests/Cellar.fvflow");

        graph.Nodes.Should().HaveCount(3);
        WaitForConditionsNode wait = graph.Nodes[1].Should().BeOfType<WaitForConditionsNode>().Subject;
        wait.X.Should().Be(200);
        FactCondition condition = wait.Conditions.Conditions.Single().Should().BeOfType<FactCondition>().Subject;
        condition.Fact.Should().Be(new Tag("Item.Key.Cellar"));
        graph.Links[1].Output.Should().Be(nameof(FlowOutput.Out));
    }

    [Fact]
    public void StartsARunOfAGraphFile()
    {
        FlowGraphs graphs = _builder.WithFile("Quests/Cellar.fvflow", Cellar).Build();
        FactDatabase facts = new(new FactSettings());
        ConditionContext conditions = new(facts);

        FlowRun run = graphs.Start("Quests/Cellar.fvflow", conditions);
        facts.SetFact(new Tag("Item.Key.Cellar"), 1);

        run.IsRunning.Should().BeFalse("the key let the run reach its finish node");
    }

    [Fact]
    public void ReadsEachLoadFresh()
    {
        FlowGraphs graphs = _builder.WithFile("Quests/Cellar.fvflow", Cellar).Build();
        graphs.Load("Quests/Cellar.fvflow");
        _builder.WithFile("Quests/Cellar.fvflow", """{ "nodes": [ { "$type": "start", "id": "start" } ] }""");

        FlowGraph graph = graphs.Load("Quests/Cellar.fvflow");

        graph.Nodes.Should().ContainSingle();
    }

    [Fact]
    public void WritesAGraphThatReadsBackTheSame()
    {
        FlowGraphs graphs = _builder.WithFile("Quests/Cellar.fvflow", Cellar).Build();
        FlowGraph graph = graphs.Load("Quests/Cellar.fvflow");

        byte[] written = FlowGraphs.Write(graph, _builder.Game.Data);
        _builder.WithFile("Quests/Copy.fvflow", System.Text.Encoding.UTF8.GetString(written));
        FlowGraph copy = graphs.Load("Quests/Copy.fvflow");

        copy.Schema.Should().Be("../.schemas/flow.schema.json");
        copy.Nodes.Select(node => node.GetType()).Should().Equal(graph.Nodes.Select(node => node.GetType()));
        copy.Nodes[1].Should().BeOfType<WaitForConditionsNode>().Which.Conditions.Conditions.Should().ContainSingle();
        copy.Links.Should().HaveCount(2);
        string text = System.Text.Encoding.UTF8.GetString(written);
        text.Should().NotContain("inputs").And.NotContain("isEmpty", "only what the file sets is written");
    }

    [Fact]
    public void RefusesAnUnknownNodeType()
    {
        FlowGraphs graphs = _builder.WithFile("Quests/Bad.fvflow", """{ "nodes": [ { "$type": "teleport", "id": "a" } ] }""").Build();

        Action load = () => graphs.Load("Quests/Bad.fvflow");

        load.Should().Throw<InvalidDataException>().WithMessage("*Quests/Bad.fvflow*");
    }

    [Fact]
    public void AddsTheFlowSchemaWithEveryNodeType()
    {
        string folder = _builder.WriteSchemas();

        string path = Path.Combine(folder, "flow.schema.json");
        string text = File.ReadAllText(path);
        text.Should().Contain("waitForConditions").And.Contain("applyEffects");
    }
}
