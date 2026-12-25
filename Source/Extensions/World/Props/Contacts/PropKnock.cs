using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Props.Contacts;

/// <summary>A knock that may be heard this frame.</summary>
internal struct PropKnock
{
    public Entity Prop;
    public string Sound;
    public Vector3 Point;
    public float Volume;
    public float Pitch;
}
