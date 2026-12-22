using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Flow;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Flow;

public sealed class FlowManagerTestsBuilder : IDisposable
{
    public FlowManagerTestsBuilder()
    {
        Resources = new TestResources();
        Tags = new TagRegistry();
        Rules = new RuleTypes(Tags);
        RuleChanges = new RuleChanges();
        Facts = new FactDatabase(Tags, RuleChanges);
        EntityTags = new TagTable(Tags, RuleChanges);
        Entities = new EntityManager();
        Names = new EntityNames(Entities);
        Calls = new List<string>();
    }

    public TestResources Resources { get; }

    public TagRegistry Tags { get; }

    public RuleTypes Rules { get; }

    private FlowManager? _flow;

    public RuleChanges RuleChanges { get; }

    public FactDatabase Facts { get; }

    public TagTable EntityTags { get; }

    public EntityManager Entities { get; }

    public EntityNames Names { get; }

    /// <summary>What the test nodes did, in order: "watch.Update", "choice.Leave".</summary>
    public List<string> Calls { get; }

    public FlowManagerTestsBuilder WithFile(string path, string json)
    {
        Resources.Files.Add(path, json);
        return this;
    }

    public FlowManager Build()
    {
        FlowManager flow = new FlowManager(Tags, Rules, Facts, EntityTags, RuleChanges, Entities, Names, Resources.Resources, Resources.Log.Category("Flow"));
        _flow = flow;
        flow.Nodes.Register("stop", ReadStop);
        flow.Nodes.Register("watch", ReadWatch);
        flow.Nodes.Register("choice", ReadChoice, new string[] { "first", "second" });
        flow.Nodes.Register("push", ReadPush);
        return flow;
    }

    /// <summary>The frame's step for flows: facts and tags publish what changed, then the flows run.</summary>
    public void Step(FlowManager flow, float seconds)
    {
        Facts.Update();
        EntityTags.Update();
        flow.Update(seconds);
    }

    public RuleContext Context()
    {
        return new RuleContext(Entity.None, Entity.None, Facts, EntityTags, Entities);
    }

    public int CountWarnings(string text)
    {
        int count = 0;
        for (int i = 0; i < Resources.Output.Count; i++)
        {
            if (Resources.Output.GetText(i).ToString().Contains(text, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    public void Dispose()
    {
        Resources.Dispose();
    }

    private FlowNode ReadStop(JsonElement data)
    {
        return new StopNode(Calls, _flow!);
    }

    private FlowNode ReadWatch(JsonElement data)
    {
        return new WatchNode(Calls);
    }

    private FlowNode ReadChoice(JsonElement data)
    {
        return new ChoiceNode(Calls);
    }

    private FlowNode ReadPush(JsonElement data)
    {
        return new PushNode(Calls);
    }

    /// <summary>Sends the node "ask" on by its first way in its own turn, and is done.</summary>
    public sealed class PushNode : FlowNode
    {
        private readonly List<string> _calls;

        public PushNode(List<string> calls)
        {
            _calls = calls;
        }

        public override FlowStatusType Update(FlowRun run, float seconds)
        {
            _calls.Add("push.Update");
            FlowNode ask = run.Graph.Find("ask")!;
            run.Continue(ask, 0);
            return FlowStatusType.Done;
        }
    }

    /// <summary>Stops the run it is in as it is entered, as an effect may, and is done.</summary>
    public sealed class StopNode : FlowNode
    {
        private readonly List<string> _calls;
        private readonly FlowManager _flow;

        public StopNode(List<string> calls, FlowManager flow)
        {
            _calls = calls;
            _flow = flow;
        }

        public override void Enter(FlowRun run)
        {
            _calls.Add("stop.Enter");
            _flow.Stop(run);
        }

        public override FlowStatusType Update(FlowRun run, float seconds)
        {
            return FlowStatusType.Done;
        }

        public override void Leave(FlowRun run)
        {
            _calls.Add("stop.Leave");
        }
    }

    /// <summary>Waits on facts and says each time it was asked.</summary>
    public sealed class WatchNode : FlowNode
    {
        private readonly List<string> _calls;

        public WatchNode(List<string> calls)
        {
            _calls = calls;
        }

        public override FlowWaitType WaitsOn
        {
            get
            {
                return FlowWaitType.Facts;
            }
        }

        public override FlowStatusType Update(FlowRun run, float seconds)
        {
            _calls.Add("watch.Update");
            return FlowStatusType.Waiting;
        }
    }

    /// <summary>Waits for a choice from outside, as a dialogue does.</summary>
    public sealed class ChoiceNode : FlowNode
    {
        private readonly List<string> _calls;

        public ChoiceNode(List<string> calls)
        {
            _calls = calls;
        }

        public override FlowWaitType WaitsOn
        {
            get
            {
                return FlowWaitType.Signal;
            }
        }

        public override void Enter(FlowRun run)
        {
            _calls.Add("choice.Enter");
        }

        public override FlowStatusType Update(FlowRun run, float seconds)
        {
            return FlowStatusType.Waiting;
        }

        public override void Leave(FlowRun run)
        {
            _calls.Add("choice.Leave");
        }
    }
}
