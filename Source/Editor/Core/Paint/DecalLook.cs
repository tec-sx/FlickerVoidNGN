using System.Numerics;

namespace Straylight.Editor.Core.Paint;

/// <summary>How decals of one material are laid: what the tool has for it while others are in hand.</summary>
internal sealed class DecalLook
{
    /// <summary>Metres across the picture, whose own shape gives its height.</summary>
    public double Width = 1;

    /// <summary>How deep it shines, half of it into what it lies on.</summary>
    public double Depth = 0.3;

    /// <summary>Degrees from upright (<see cref="DecalPose"/>), from -180 to 180.</summary>
    public double Turn;

    /// <summary>0 to 1.</summary>
    public double Opacity = 1;

    /// <summary>Each one laid is turned another way.</summary>
    public bool TurnsAtRandom;

    /// <summary>As the decal had it that this was taken from; the panel leaves both to the inspector.</summary>
    public int Order;

    public Vector2 Tiling = Vector2.One;
}
