using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>A named place on a thing, in its own space, that a timeline's clip reaches, looks at or warps to (<c>Handle</c>).</summary>
public struct ReachPlace
{
    public string Name;

    public Vector3 Position;

    public Quaternion Rotation;
}
