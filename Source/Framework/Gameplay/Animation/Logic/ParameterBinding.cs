using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// Fills a parameter from a source the game names (<c>Mover.Speed</c>), each frame, without code: the source's value is remapped,
/// read through a curve and smoothed, each when given.
/// </summary>
public sealed class ParameterBinding : IAnimationData
{
    /// <summary>The source's name, as registered with <see cref="AnimationBindings"/> or built in (<c>Motion.Speed</c>).</summary>
    public string From = "";

    public BindingRemap? Remap;

    /// <summary>Keys of a curve the remapped value is read through, each at an input above the one before; none reads it straight.</summary>
    public List<Vector2> Curve = new List<Vector2>();

    /// <summary>The seconds the parameter takes to come most of the way to a new value; 0 takes it at once.</summary>
    public float Smoothing;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        From = reader.ReadString(data, "from", From);
        Remap = reader.ReadOptionalObject(data, "remap", Remap);
        Curve = reader.ReadVector2List(data, "curve", Curve);
        Smoothing = reader.ReadFloat(data, "smoothing", Smoothing);
    }
}
