using Straylight.Framework.Entities;

namespace Straylight.Framework.Scenes;

/// <summary>A copy spawned into a scene, as a save keeps it so the copy can be spawned again with the same ids.</summary>
internal struct SpawnRecord
{
    public string Template;
    public EntityId Root;
    public EntityId Parent;
    public Transform Place;
}
