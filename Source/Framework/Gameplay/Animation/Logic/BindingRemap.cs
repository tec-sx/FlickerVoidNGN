using System;
using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>Maps a bound value from one range onto another, held within it unless told not to.</summary>
public sealed class BindingRemap : IAnimationData
{
    /// <summary>The range of the source, from its X to its Y.</summary>
    public Vector2 From = new Vector2(0, 1);

    /// <summary>The range it is mapped onto, from its X to its Y.</summary>
    public Vector2 To = new Vector2(0, 1);

    public bool Clamp = true;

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

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        From = reader.ReadVector2(data, "from", From);
        To = reader.ReadVector2(data, "to", To);
        Clamp = reader.ReadBool(data, "clamp", Clamp);
    }
}
