using System.Text.Json;
using System.Text.Json.Serialization;
using Straylight.Engine.Managers.Threads;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Tests.Scenes;

public sealed class SceneManagerTestsBuilder : IDisposable
{
    private int _workers;

    public SceneManagerTestsBuilder()
    {
        Resources = new TestResources();
        Entities = new EntityManager();
        Names = new EntityNames(Entities);
        Transforms = new TransformManager();
        Kinds = new ComponentKinds();
        Tags = new TagRegistry();
        EntityTags = new TagTable(Tags, new RuleChanges());
        Swings = new ComponentTable<Swing>();
        Calls = new List<string>();
        Targets = new TargetKind(Calls);
    }

    public TestResources Resources { get; }

    public ThreadManager? Threads { get; private set; }

    public EntityManager Entities { get; }

    public EntityNames Names { get; }

    public TransformManager Transforms { get; }

    public ComponentKinds Kinds { get; }

    public TagRegistry Tags { get; }

    public TagTable EntityTags { get; }

    public ComponentTable<Swing> Swings { get; }

    public TargetKind Targets { get; }

    /// <summary>The kinds' calls, in order: "doorSwing.Read 2", "target.Activate 1".</summary>
    public List<string> Calls { get; }

    public SceneManagerTestsBuilder WithFile(string path, string json)
    {
        Resources.Files.Add(path, json);
        return this;
    }

    /// <summary>Worker threads, so the scene travelled to is read in the background; without any it is read at once.</summary>
    public SceneManagerTestsBuilder WithWorkers(int workers)
    {
        _workers = workers;
        return this;
    }

    public SceneManager Build()
    {
        Threads = new ThreadManager(_workers, Resources.Log.Category("Threads"));
        Kinds.Register(new TransformKind(Transforms));
        Kinds.Register(new TagKind(EntityTags, Tags));
        Kinds.Register(new RecordingKind<Swing>("doorSwing", SceneManagerTestsJson.Default.Swing, Swings, 20, Calls));
        Kinds.Register(Targets);
        return new SceneManager(Entities, Names, Transforms, Kinds, Tags, EntityTags, new RuleChanges(), Resources.Resources, Threads, Resources.Log.Category("Scenes"));
    }

    /// <summary>What a frame's end does: the scenes' turn, then destroyed rows removed and their indices freed.</summary>
    public void EndFrame(SceneManager scenes)
    {
        scenes.Update();
        ReadOnlySpan<Entity> destroyed = Entities.Destroyed;
        scenes.RemoveDestroyed(destroyed);
        ReadOnlySpan<ComponentKind> kinds = Kinds.All;
        for (int i = 0; i < kinds.Length; i++)
        {
            kinds[i].RemoveDestroyed(destroyed);
        }

        Names.RemoveDestroyed(destroyed);
        Entities.Sweep();
    }

    public Entity Find(ulong id)
    {
        return Names.Find(new EntityId(id));
    }

    public int CountWarnings(string text)
    {
        int count = 0;
        for (int i = 0; i < Resources.Output.Count; i++)
        {
            string line = Resources.Output.GetText(i).ToString();
            if (line.Contains(text, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    public void Dispose()
    {
        if (Threads is not null)
        {
            Threads.Dispose();
        }

        Resources.Dispose();
    }

    public struct Swing
    {
        public float Angle;
        public bool Locked;
    }

    /// <summary>A kit's kind as kits declare one, saying when its rows were read and activated.</summary>
    public sealed class RecordingKind<T> : ComponentKind<T> where T : struct
    {
        private readonly List<string> _calls;

        public RecordingKind(string name, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> json, ComponentTable<T> table, int order, List<string> calls)
            : base(name, json, table, order, true)
        {
            _calls = calls;
        }

        public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
        {
            _calls.Add(Name + ".Read " + entities.Length);
            base.Read(entities, data, context);
        }

        public override void Activate(ReadOnlySpan<Entity> entities)
        {
            _calls.Add(Name + ".Activate " + entities.Length);
        }
    }

    /// <summary>A kind whose rows point at another entity: <c>"target": { "entity": "&lt;id&gt;" }</c>.</summary>
    public sealed class TargetKind : ComponentKind
    {
        private readonly List<string> _calls;
        private readonly Dictionary<Entity, Entity> _targets = new Dictionary<Entity, Entity>();

        public TargetKind(List<string> calls)
            : base("target", 50)
        {
            _calls = calls;
        }

        public Entity GetTarget(Entity entity)
        {
            return _targets[entity];
        }

        public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
        {
            _calls.Add(Name + ".Read " + entities.Length);
            for (int i = 0; i < entities.Length; i++)
            {
                string? text = data[i].GetProperty("entity").GetString();
                EntityId id = EntityId.Parse(text);
                Entity target = context.Resolve(i, id);
                if (target.IsNone)
                {
                    context.Problem(i, "its target is not loaded");
                }

                _targets[entities[i]] = target;
            }
        }

        public override void Write(Entity entity, Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteString("entity", "0000000000000000");
            writer.WriteEndObject();
        }

        public override bool Has(Entity entity)
        {
            return _targets.ContainsKey(entity);
        }

        public override void Remove(Entity entity)
        {
            _targets.Remove(entity);
        }

        public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
        {
            for (int i = 0; i < destroyed.Length; i++)
            {
                _targets.Remove(destroyed[i]);
            }
        }

        public override void Activate(ReadOnlySpan<Entity> entities)
        {
            _calls.Add(Name + ".Activate " + entities.Length);
        }

        public override void Deactivate(ReadOnlySpan<Entity> entities)
        {
            _calls.Add(Name + ".Deactivate " + entities.Length);
        }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[JsonSerializable(typeof(SceneManagerTestsBuilder.Swing))]
internal sealed partial class SceneManagerTestsJson : JsonSerializerContext
{
}
