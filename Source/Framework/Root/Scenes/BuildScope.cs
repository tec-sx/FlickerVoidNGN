using Straylight.Framework.Entities;

namespace Straylight.Framework.Scenes;

/// <summary>How a file's local ids become ids of the scene: as they are in a scene, combined with the placement's inside a copy.</summary>
internal readonly struct BuildScope
{
    public readonly EntityId Base;
    public readonly EntityId LocalRoot;

    public BuildScope(EntityId placement, EntityId localRoot)
    {
        Base = placement;
        LocalRoot = localRoot;
    }

    public EntityId Map(EntityId local)
    {
        if (local.IsNone || Base.IsNone)
        {
            return local;
        }

        if (local == LocalRoot)
        {
            return Base;
        }

        return Base.Combine(local);
    }
}
