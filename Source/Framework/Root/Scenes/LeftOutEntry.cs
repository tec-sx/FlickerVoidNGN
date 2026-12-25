using Straylight.Framework.Entities;

namespace Straylight.Framework.Scenes;

/// <summary>A scene file's entry a carried entity stands in for, with the place the file gave it.</summary>
internal struct LeftOutEntry
{
    public EntityId Id;
    public EntityId Parent;
    public Transform Place;
}
