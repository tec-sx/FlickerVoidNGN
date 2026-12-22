using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Tests.Sweeps;

namespace Straylight.Framework.Tests.Flow;

public class FlowManagerTests
{
    private const string Quest = """
        {
          "nodes": [
            { "type": "start", "id": "start", "x": 0, "y": 0 },
            { "type": "applyEffects", "id": "given", "effects": [ { "type": "setFact", "fact": "Quest.Cellar.Given" } ] },
            { "type": "wait", "id": "pause", "seconds": 1 },
            { "type": "waitFor", "id": "found", "conditions": [ { "type": "fact", "fact": "Found.CellarKey" } ] },
            { "type": "branch", "id": "drunk", "conditions": [ { "type": "fact", "fact": "Status.Drunk" } ] },
            { "type": "applyEffects", "id": "sober", "effects": [ { "type": "setFact", "fact": "Quest.Cellar.Sober" } ] },
            { "type": "end", "id": "end" }
          ],
          "links": [
            { "from": "start", "to": "given" },
            { "from": "given", "to": "pause" },
            { "from": "pause", "to": "found" },
            { "from": "found", "to": "drunk" },
            { "from": "drunk", "output": "false", "to": "sober" },
            { "from": "drunk", "output": "true", "to": "end" },
            { "from": "sober", "to": "end" }
          ]
        }
        """;

    [Fact]
    public void TheKindsOfNodeAreListedInTheOrderDeclaredWithTheirOutputs()
    {
        using FlowManagerTestsBuilder builder = new FlowManagerTestsBuilder();
        FlowManager flow = builder.Build();

        FlowNodeTypes types = flow.Nodes;

        types.GetName(0).Should().Be("start");
        types.Count.Should().BeGreaterThan(6);
        types.GetName(types.Count - 1).Should().Be("push");
        types.GetOutputs("branch").ToArray().Should().Equal("true", "false");
        types.GetOutputs("wait").IsEmpty.Should().BeTrue("a node with one output names none");
        types.Has("ring").Should().BeFalse();
    }

    [Fact]
    public void ARunGoesThroughItsNodesWaitingOnTimeAndFacts()
    {
        using FlowManagerTestsBuilder builder = NewBuilder();
        FlowManager flow = builder.Build();
        FlowGraph graph = flow.Load("Quests/Cellar.slflow");

        FlowRun run = flow.Start(graph, builder.Context());
        bool givenBeforeTheUpdate = builder.Facts.GetBool(builder.Tags.Get("Quest.Cellar.Given"));
        builder.Step(flow, 0.1f);
        bool given = builder.Facts.GetBool(builder.Tags.Get("Quest.Cellar.Given"));
        builder.Step(flow, 0.5f);
        bool stillPausing = run.IsLive(graph.Find("pause"));
        builder.Step(flow, 0.6f);
        bool waitingForTheKey = run.IsLive(graph.Find("found"));
        builder.Facts.Set(builder.Tags.Get("Found.CellarKey"), FactValue.From(true));
        builder.Step(flow, 0.1f);

        givenBeforeTheUpdate.Should().BeFalse();
        given.Should().BeTrue();
        stillPausing.Should().BeTrue();
        waitingForTheKey.Should().BeTrue();
        builder.Facts.GetBool(builder.Tags.Get("Quest.Cellar.Sober")).Should().BeTrue();
        run.IsFinished.Should().BeTrue();
        flow.Running.Length.Should().Be(0);
        flow.Finished.ToArray().Should().Equal(run);
    }

    [Fact]
    public void ABranchFollowsTheOutputItsConditionsChoose()
    {
        using FlowManagerTestsBuilder builder = NewBuilder();
        FlowManager flow = builder.Build();
        FlowGraph graph = flow.Load("Quests/Cellar.slflow");
        builder.Facts.Set(builder.Tags.Get("Status.Drunk"), FactValue.From(true));
        builder.Facts.Set(builder.Tags.Get("Found.CellarKey"), FactValue.From(true));

        FlowRun run = flow.Start(graph, builder.Context());
        builder.Step(flow, 0.1f);
        builder.Step(flow, 2);

        run.IsFinished.Should().BeTrue();
        builder.Facts.GetBool(builder.Tags.Get("Quest.Cellar.Sober")).Should().BeFalse();
    }

    [Fact]
    public void ANodeWaitingOnFactsIsAskedAgainOnlyWhenTheyChanged()
    {
        string graphText = """
            { "nodes": [ { "type": "start", "id": "start" }, { "type": "watch", "id": "watch" } ],
              "links": [ { "from": "start", "to": "watch" } ] }
            """;
        using FlowManagerTestsBuilder builder = NewBuilder().WithFile("Watch.slflow", graphText);
        FlowManager flow = builder.Build();
        FlowGraph graph = flow.Load("Watch.slflow");
        flow.Start(graph, builder.Context());

        builder.Step(flow, 0.1f);
        builder.Step(flow, 0.1f);
        builder.Step(flow, 0.1f);
        int calmFrames = builder.Calls.Count;
        builder.Facts.Set(builder.Tags.Get("Found.CellarKey"), FactValue.From(true));
        builder.Step(flow, 0.1f);
        builder.EntityTags.Grant(new Entity(1, 1), builder.Tags.Get("Status.Drunk"));
        builder.Step(flow, 0.1f);

        calmFrames.Should().Be(1);
        builder.Calls.Count.Should().Be(3);
    }

    [Fact]
    public void ANodeWaitingForAChoiceGoesOnByTheOutputChosenFromOutside()
    {
        string graphText = """
            { "nodes": [
                { "type": "start", "id": "start" },
                { "type": "choice", "id": "ask" },
                { "type": "applyEffects", "id": "first", "effects": [ { "type": "setFact", "fact": "Quest.Cellar.Given" } ] },
                { "type": "applyEffects", "id": "second", "effects": [ { "type": "setFact", "fact": "Quest.Cellar.Sober" } ] } ],
              "links": [ { "from": "start", "to": "ask" }, { "from": "ask", "output": "first", "to": "first" },
                         { "from": "ask", "output": "second", "to": "second" } ] }
            """;
        using FlowManagerTestsBuilder builder = NewBuilder().WithFile("Ask.slflow", graphText);
        FlowManager flow = builder.Build();
        FlowGraph graph = flow.Load("Ask.slflow");
        FlowRun run = flow.Start(graph, builder.Context());
        builder.Step(flow, 0.1f);
        builder.Step(flow, 0.1f);

        run.Continue(graph.Find("ask")!, 1);
        builder.Step(flow, 0.1f);

        builder.Calls.Should().Equal("choice.Enter", "choice.Leave");
        builder.Facts.GetBool(builder.Tags.Get("Quest.Cellar.Sober")).Should().BeTrue();
        builder.Facts.GetBool(builder.Tags.Get("Quest.Cellar.Given")).Should().BeFalse();
        run.IsFinished.Should().BeTrue();
    }

    [Fact]
    public void BranchesFromOneOutputRunSideBySideAndStoppingLeavesEveryLiveNode()
    {
        string graphText = """
            { "nodes": [ { "type": "start", "id": "start" }, { "type": "choice", "id": "a" }, { "type": "choice", "id": "b" } ],
              "links": [ { "from": "start", "to": "a" }, { "from": "start", "to": "b" } ] }
            """;
        using FlowManagerTestsBuilder builder = NewBuilder().WithFile("Both.slflow", graphText);
        FlowManager flow = builder.Build();
        FlowGraph graph = flow.Load("Both.slflow");
        FlowRun run = flow.Start(graph, builder.Context());
        builder.Step(flow, 0.1f);
        bool bothLive = run.IsLive(graph.Find("a")) && run.IsLive(graph.Find("b"));

        flow.Stop(run);

        bothLive.Should().BeTrue();
        builder.Calls.Should().Equal("choice.Enter", "choice.Enter", "choice.Leave", "choice.Leave");
        run.IsFinished.Should().BeTrue();
        flow.Running.Length.Should().Be(0);
    }

    [Fact]
    public void ALoopOfNodesThatNeverWaitIsCutWithAWarning()
    {
        string graphText = """
            { "nodes": [ { "type": "start", "id": "start" },
                         { "type": "applyEffects", "id": "again", "effects": [ { "type": "addFact", "fact": "Money.Gold", "amount": 1 } ] } ],
              "links": [ { "from": "start", "to": "again" }, { "from": "again", "to": "again" } ] }
            """;
        using FlowManagerTestsBuilder builder = NewBuilder().WithFile("Loop.slflow", graphText);
        builder.Tags.Declare("Money.Gold");
        FlowManager flow = builder.Build();
        FlowGraph graph = flow.Load("Loop.slflow");
        flow.Start(graph, builder.Context());

        builder.Step(flow, 0.1f);

        builder.CountWarnings("Loop.slflow").Should().Be(1);
        builder.Facts.GetInt(builder.Tags.Get("Money.Gold")).Should().BeLessThan(2000);
    }

    [Fact]
    public void AGraphWithANodeNobodyDeclaredIsNotLoaded()
    {
        string graphText = """{ "nodes": [ { "type": "start", "id": "start" }, { "type": "dance", "id": "dance" } ], "links": [] }""";
        using FlowManagerTestsBuilder builder = NewBuilder().WithFile("Dance.slflow", graphText);
        FlowManager flow = builder.Build();

        Action load = () => flow.Load("Dance.slflow");

        load.Should().Throw<ResourceException>().WithMessage("*dance*");
    }

    [Fact]
    public void ASaveKeepsWhereEachRunStands()
    {
        using FlowManagerTestsBuilder builder = NewBuilder();
        FlowManager flow = builder.Build();
        FlowGraph graph = flow.Load("Quests/Cellar.slflow");
        Entity innkeeper = builder.Entities.Create();
        builder.Names.Set(innkeeper, new EntityId(0xa5), "Innkeeper");
        RuleContext context = new RuleContext(innkeeper, Entity.None, builder.Facts, builder.EntityTags, builder.Entities);
        flow.Start(graph, context);
        builder.Step(flow, 0.1f);
        builder.Step(flow, 0.4f);
        FlowSection section = new FlowSection(flow);
        SaveWriter writer = new SaveWriter(builder.Tags);
        section.Write(writer);
        builder.Step(flow, 1);

        SaveReader reader = new SaveReader(writer.Written, builder.Tags);
        section.Read(ref reader, section.Version);
        FlowRun run = flow.Running[0];
        builder.Step(flow, 0.5f);
        bool pausing = run.IsLive(graph.Find("pause"));
        builder.Step(flow, 0.2f);

        flow.Running.Length.Should().Be(1);
        run.Context.Instigator.Should().Be(innkeeper);
        pausing.Should().BeTrue();
        run.IsLive(graph.Find("found")).Should().BeTrue();
    }

    private static FlowManagerTestsBuilder NewBuilder()
    {
        FlowManagerTestsBuilder builder = new FlowManagerTestsBuilder().WithFile("Quests/Cellar.slflow", Quest);
        builder.Tags.Declare("Quest.Cellar.Given");
        builder.Tags.Declare("Quest.Cellar.Sober");
        builder.Tags.Declare("Found.CellarKey");
        builder.Tags.Declare("Status.Drunk");
        return builder;
    }

    [Fact]
    public void ANodeWaitingOnFactsHearsAChangeMadeWhileTheFlowsStoodStill()
    {
        string graphText = """
            { "nodes": [ { "type": "start", "id": "start" }, { "type": "watch", "id": "watch" } ],
              "links": [ { "from": "start", "to": "watch" } ] }
            """;
        using FlowManagerTestsBuilder builder = NewBuilder().WithFile("Watch.slflow", graphText);
        FlowManager flow = builder.Build();
        flow.Start(flow.Load("Watch.slflow"), builder.Context());
        builder.Step(flow, 0.1f);

        builder.Facts.Set(builder.Tags.Get("Found.CellarKey"), FactValue.From(true));
        builder.Facts.Update();
        builder.Facts.Update();
        builder.Step(flow, 0.1f);

        builder.Calls.Count.Should().Be(2);
    }

    [Fact]
    public void ANodeRenamedSinceASaveIsFoundByItsFormerId()
    {
        FlowRun run = LoadIntoChanged("\"id\": \"found\"", "\"id\": \"key\", \"was\": [\"found\"]", "\"found\"", "\"key\"", out List<string> lines, out int running);

        run.IsLive(run.Graph.Find("key")).Should().BeTrue();
        run.IsLost.Should().BeFalse();
        running.Should().Be(1);
        lines.Should().BeEmpty();
    }

    [Fact]
    public void ARunWhoseNodeIsGoneIsToldAndStaysParked()
    {
        FlowRun run = LoadIntoChanged("\"id\": \"found\"", "\"id\": \"key\"", "\"found\"", "\"key\"", out List<string> lines, out int running);

        run.IsLost.Should().BeTrue();
        run.IsFinished.Should().BeFalse();
        running.Should().Be(1);
        lines.Should().ContainSingle(line => line.Contains("Quests/Cellar.slflow") && line.Contains("'found'"));
    }

    [Fact]
    public void ANodeThatSendsAnotherOnInItsTurnSkipsNoNode()
    {
        string graphText = """
            { "nodes": [ { "type": "start", "id": "start" }, { "type": "choice", "id": "ask" }, { "type": "push", "id": "push" },
                { "type": "applyEffects", "id": "first", "effects": [ { "type": "setFact", "fact": "Quest.Cellar.Given" } ] } ],
              "links": [ { "from": "start", "to": "ask" }, { "from": "start", "to": "push" }, { "from": "ask", "output": "first", "to": "first" } ] }
            """;
        using FlowManagerTestsBuilder builder = NewBuilder().WithFile("Push.slflow", graphText);
        FlowManager flow = builder.Build();
        FlowRun run = flow.Start(flow.Load("Push.slflow"), builder.Context());

        builder.Step(flow, 0.1f);
        builder.Step(flow, 0.1f);
        builder.Step(flow, 0.1f);

        builder.Calls.Should().Equal("choice.Enter", "push.Update", "choice.Leave");
        builder.Facts.GetBool(builder.Tags.Get("Quest.Cellar.Given")).Should().BeTrue();
        run.IsFinished.Should().BeTrue();
    }

    // Saves a run waiting for the key, then loads it into the game whose graph has the texts replaced.
    private static FlowRun LoadIntoChanged(string old, string now, string oldId, string newId, out List<string> lines, out int running)
    {
        using FlowManagerTestsBuilder saved = NewBuilder();
        FlowManager flow = saved.Build();
        flow.Start(flow.Load("Quests/Cellar.slflow"), saved.Context());
        saved.Step(flow, 0.1f);
        saved.Step(flow, 0.1f);
        saved.Step(flow, 1.1f);
        saved.Step(flow, 0.1f);
        SaveWriter writer = new SaveWriter(saved.Tags);
        FlowSection section = new FlowSection(flow);
        section.Write(writer);

        string changed = Quest.Replace(old, "@").Replace(oldId, newId).Replace("@", now);
        using FlowManagerTestsBuilder loaded = NewBuilder();
        loaded.Resources.Files.Add("Quests/Cellar.slflow", changed);
        FlowManager after = loaded.Build();
        SaveReader reader = new SaveReader(writer.Written, loaded.Tags);
        FlowSection laid = new FlowSection(after);
        laid.Read(ref reader, laid.Version);
        loaded.Step(after, 0.1f);
        running = after.Running.Length;
        lines = new List<string>(loaded.Resources.Lines);
        return after.Running[0];
    }

    [Fact]
    public void ARunStoppedByANodeOfItsOwnLeavesItsNodesOnceTheTurnIsDone()
    {
        using FlowManagerTestsBuilder builder = NewBuilder().WithFile("Quests/Stops.slflow", """
            { "nodes": [ { "type": "start", "id": "start" }, { "type": "choice", "id": "ask" }, { "type": "stop", "id": "stop" },
                { "type": "watch", "id": "after" } ],
              "links": [ { "from": "start", "to": "ask" }, { "from": "start", "to": "stop" }, { "from": "stop", "to": "after" } ] }
            """);
        FlowManager flow = builder.Build();
        FlowRun run = flow.Start(flow.Load("Quests/Stops.slflow"), builder.Context());

        builder.Step(flow, 0.1f);
        builder.Step(flow, 0.1f);

        builder.Calls.Should().Equal("choice.Enter", "stop.Enter", "stop.Leave", "choice.Leave");
        run.IsFinished.Should().BeTrue();
        flow.Running.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void NoWrongValueInAGraphPassesUntold()
    {
        const string Sample = """
            { "start": "begin",
              "nodes": [ { "id": "begin", "type": "applyEffects", "was": [ "first" ], "effects": [ { "type": "addFact", "fact": "Bell.Rung", "amount": 2 } ] },
                { "id": "ask", "type": "waitFor", "conditions": { "mode": "any", "conditions": [ { "type": "hasTag", "tag": "Status.Drunk", "on": "target" } ] } },
                { "id": "rest", "type": "wait", "seconds": 1 } ],
              "links": [ { "from": "begin", "to": "rest", "output": 0 } ] }
            """;

        SweepResult result = Sweep.Run(Sample, ReadsWithAWord, TimeSpan.FromSeconds(5));

        result.Thrown.Should().BeEmpty(result.ToString());
        result.Hung.Should().BeEmpty(result.ToString());
        result.SilentWrongKinds.Should().BeEmpty(result.ToString());
    }

    private static bool ReadsWithAWord(SweepCase item)
    {
        using FlowManagerTestsBuilder builder = new FlowManagerTestsBuilder().WithFile("Flows/Case.slflow", item.Json);
        builder.Tags.Declare("Bell.Rung");
        builder.Tags.Declare("Status.Drunk");
        FlowManager flow = builder.Build();
        try
        {
            flow.Load("Flows/Case.slflow");
            return false;
        }
        catch (ResourceException)
        {
            return true;
        }
    }
}
