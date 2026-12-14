using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>
/// Fills a parameter from a source the game names (<c>Mover.Speed</c>), each frame, without code: the source's value is remapped,
/// read through a curve and smoothed, each when given.
/// </summary>
public sealed class ParameterBinding
{
    /// <summary>The source's name, as registered with <see cref="AnimationBindings"/> or built in (<c>Motion.Speed</c>).</summary>
    public string From { get; set; } = "";

    public BindingRemap? Remap { get; set; }

    /// <summary>Keys of a curve the remapped value is read through, each at an input above the one before; none reads it straight.</summary>
    public List<Vector2> Curve { get; set; } = [];

    /// <summary>The seconds the parameter takes to come most of the way to a new value; 0 takes it at once.</summary>
    public float Smoothing { get; set; }
}
