using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>Maps a bound value from one range onto another, held within it unless told not to.</summary>
public sealed class BindingRemap
{
    /// <summary>The range of the source, from its X to its Y.</summary>
    public Vector2 From { get; set; } = new(0, 1);

    /// <summary>The range it is mapped onto, from its X to its Y.</summary>
    public Vector2 To { get; set; } = new(0, 1);

    public bool Clamp { get; set; } = true;

    public float Apply(float value)
    {
        float span = From.Y - From.X;
        float amount = 0;
        if (MathF.Abs(span) > 1e-9f)
        {
            amount = (value - From.X) / span;
        }

        if (Clamp)
        {
            amount = Math.Clamp(amount, 0, 1);
        }

        return To.X + ((To.Y - To.X) * amount);
    }
}
