using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>Reads its input through a curve of keys, each an input (X) and its value (Y): straight between keys, level beyond the ends.</summary>
public sealed class CurveNode : ValueNode
{
    private static readonly GraphPin[] InputPins = new GraphPin[] { GraphPin.Value("In") };

    public List<Vector2> Keys = new List<Vector2>();

    protected override IReadOnlyList<GraphPin> Pins => InputPins;

    protected internal override object? Compile(GraphCompileContext context)
    {
        bool rising = Keys.Count > 0;
        for (int key = 1; key < Keys.Count; key++)
        {
            rising &= Keys[key].X > Keys[key - 1].X;
        }

        if (!rising)
        {
            throw context.Error("needs keys, each at an input above the one before.");
        }

        return null;
    }

    protected internal override float Evaluate(NodeContext context)
    {
        float input = context.Value(0);
        return KeyedCurve.Evaluate(Keys, input);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Keys = reader.ReadVector2List(data, "keys", Keys);
    }
}
