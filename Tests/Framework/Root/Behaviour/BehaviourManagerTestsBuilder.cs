using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Behaviour;

public sealed class BehaviourManagerTestsBuilder : IDisposable
{
    public const string Resident = """
        {
          "turnSeconds": 1,
          "keys": ["Resident.Target", "Resident.Home"],
          "targetKey": "Resident.Target",
          "states": [
            { "name": "Resident.Rest", "tasks": [ { "type": "wait", "seconds": 2 } ],
              "transitions": [ { "on": "succeeded", "to": "Resident.Walk" }, { "signal": "Signal.Seen", "to": "Resident.Watch" } ] },
            { "name": "Resident.Walk", "tasks": [ { "type": "record" } ],
              "transitions": [ { "on": "completed", "to": "Resident.Rest" }, { "signal": "Signal.Seen", "to": "Resident.Watch" } ] },
            { "name": "Resident.Watch",
              "children": [
                { "name": "Resident.Watch.Drunk", "conditions": [ { "type": "fact", "fact": "Status.Drunk" } ],
                  "tasks": [ { "type": "setValue", "key": "Resident.Home", "number": 3 } ] },
                { "name": "Resident.Watch.Stare", "tasks": [ { "type": "record" } ] }
              ],
              "transitions": [ { "signal": "Signal.Lost", "to": "Resident.Rest" }, { "signal": "Signal.Gone", "to": "end" } ] }
          ]
        }
        """;

    public BehaviourManagerTestsBuilder()
    {
        Resources = new TestResources();
        Tags = new TagRegistry();
        Rules = new RuleTypes(Tags);
        Facts = new FactDatabase(Tags, new RuleChanges());
        EntityTags = new TagTable(Tags, new RuleChanges());
        Entities = new EntityManager();
        Names = new EntityNames(Entities);
        Calls = new List<string>();
        Tags.Declare("Status.Drunk");
        Tags.Declare("Signal.Seen");
        Tags.Declare("Signal.Lost");
        Tags.Declare("Signal.Gone");
        Tags.Declare("Signal.Heard");
        Resources.Files.Add("Trees/Resident.slstates", Resident);
    }

    public TestResources Resources { get; }

    public TagRegistry Tags { get; }

    public RuleTypes Rules { get; }

    public FactDatabase Facts { get; }

    public TagTable EntityTags { get; }

    public EntityManager Entities { get; }

    public EntityNames Names { get; }

    /// <summary>What the record task was told: "Enter 3", "Update 3", "Leave 1".</summary>
    public List<string> Calls { get; }

    public BehaviourManagerTestsBuilder WithFile(string path, string json)
    {
        Resources.Files.Add(path, json);
        return this;
    }

    public BehaviourManager Build()
    {
        BehaviourManager behaviour = new BehaviourManager(Tags, Rules, Facts, EntityTags, Entities, Names, Resources.Resources, Resources.Log.Category("Behaviour"));
        behaviour.Tasks.Register("record", ReadRecord);
        return behaviour;
    }

    /// <summary>An entity with a file id, as a scene would make it.</summary>
    public Entity CreateAgent(ulong id)
    {
        Entity entity = Entities.Create();
        Names.Set(entity, new EntityId(id), null);
        return entity;
    }

    public void Dispose()
    {
        Resources.Dispose();
    }

    private BehaviourTask ReadRecord(FieldReader fields)
    {
        return new RecordTask(Calls);
    }

    /// <summary>Runs until it is told to end: says how many agents it was handed at each call.</summary>
    public sealed class RecordTask : BehaviourTask
    {
        private readonly List<string> _calls;

        public RecordTask(List<string> calls)
        {
            _calls = calls;
        }

        /// <summary>The agents to say are done at the next update, and how.</summary>
        public readonly Dictionary<Entity, TaskStatusType> Ending = new Dictionary<Entity, TaskStatusType>();

        public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
        {
            _calls.Add("Enter " + agents.Length);
        }

        public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
        {
            _calls.Add("Update " + agents.Length);
            for (int i = 0; i < agents.Length; i++)
            {
                if (Ending.TryGetValue(agents[i], out TaskStatusType ending))
                {
                    status[i] = ending;
                    Ending.Remove(agents[i]);
                }
            }
        }

        public override void Leave(ReadOnlySpan<Entity> agents, in BehaviourContext context)
        {
            _calls.Add("Leave " + agents.Length);
        }
    }
}
