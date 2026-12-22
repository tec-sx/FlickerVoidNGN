using System.Numerics;
using System.Text;
using Straylight.Engine.Managers.Threads;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Tests.Curves;

public sealed class RailTableTestsBuilder : IDisposable
{
    public RailTableTestsBuilder()
    {
        Resources = new TestResources();
        Entities = new EntityManager();
        Names = new EntityNames(Entities);
        Transforms = new TransformManager();
        Kinds = new ComponentKinds();
        Tags = new TagRegistry();
        EntityTags = new TagTable(Tags, new RuleChanges());
        Rails = new RailTable(Transforms);
        Kinds.Register(new TransformKind(Transforms));
        Kinds.Register(new TagKind(EntityTags, Tags));
        Kinds.Register(new RailKind(Rails));
        ThreadManager threads = new ThreadManager(0, Resources.Log.Category("Threads"));
        Scenes = new SceneManager(Entities, Names, Transforms, Kinds, Tags, EntityTags, new RuleChanges(), Resources.Resources, threads, Resources.Log.Category("Scenes"));
    }

    public TestResources Resources { get; }

    public EntityManager Entities { get; }

    public EntityNames Names { get; }

    public TransformManager Transforms { get; }

    public ComponentKinds Kinds { get; }

    public TagRegistry Tags { get; }

    public TagTable EntityTags { get; }

    public RailTable Rails { get; }

    public SceneManager Scenes { get; }

    public RailTableTestsBuilder WithFile(string path, string json)
    {
        Resources.Files.Add(path, json);
        return this;
    }

    public RailTable Build()
    {
        return Rails;
    }

    /// <summary>An entity placed in the world, with no parent.</summary>
    public Entity Place(Vector3 position, Quaternion rotation)
    {
        Entity entity = Entities.Create();
        Transform place = Transform.Identity;
        place.Position = position;
        place.Rotation = rotation;
        Transforms.Add(entity, in place, Entity.None);
        return entity;
    }

    /// <summary>Every line logged, one after another.</summary>
    public string LogText()
    {
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < Resources.Output.Count; i++)
        {
            text.Append(Resources.Output.GetText(i));
            text.Append('\n');
        }

        return text.ToString();
    }

    public Entity Find(ulong id)
    {
        return Names.Find(new EntityId(id));
    }

    public void Dispose()
    {
        Resources.Dispose();
    }
}
