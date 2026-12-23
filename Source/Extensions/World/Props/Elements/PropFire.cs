using System;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Props.Elements;

/// <summary>The fire on one prop: its flames and its light.</summary>
internal sealed class PropFire
{
    public readonly Entity Prop;
    public Entity[] Flames = Array.Empty<Entity>();
    public Entity Light;

    /// <summary>How high its flames stand, in metres.</summary>
    public float Height;

    public PropFire(Entity prop)
    {
        Prop = prop;
    }
}
