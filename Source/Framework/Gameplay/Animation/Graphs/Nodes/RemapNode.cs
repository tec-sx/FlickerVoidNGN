using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>Maps its input from one range onto another, held within it unless told not to.</summary>
public sealed class RemapNode : ValueNode
{
    private static readonly GraphPin[] InputPins = new GraphPin[] { GraphPin.Value("In") };

    /// <summary>The range of the input, from its X to its Y.</summary>
    public Vector2 From = new Vector2(0, 1);

    /// <summary>The range the input is mapped onto, from its X to its Y.</summary>
    public Vector2 To = new Vector2(0, 1);

    public bool Clamp = true;

    protected override IReadOnlyList<GraphPin> Pins => InputPins;

    protected internal override float Evaluate(NodeContext context)
    {
        float input = context.Value(0);
        float span = From.Y - From.X;
        float amount = 0;
        if (MathF.Abs(span) > 1e-9f)
        {
            amount = (input - From.X) / span;
        }

        if (Clamp)
        {
            amount = Math.Clamp(amount, 0, 1);
        }

        return To.X + ((To.Y - To.X) * amount);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        From = reader.ReadVector2(data, "from", From);
        To = reader.ReadVector2(data, "to", To);
        Clamp = reader.ReadBool(data, "clamp", Clamp);
    }
}
