using System.Numerics;

namespace FlickerVoid.Engine.Animation.Graphs.Nodes;

/// <summary>Reads its input through a curve of keys, each an input (X) and its value (Y): straight between keys, level beyond the ends.</summary>
public sealed class CurveNode : ValueNode
{
    private static readonly GraphPin[] InputPins = [GraphPin.Value("In")];

    public List<Vector2> Keys { get; set; } = [];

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
        if (input <= Keys[0].X)
        {
            return Keys[0].Y;
        }

        for (int key = 1; key < Keys.Count; key++)
        {
            Vector2 next = Keys[key];
            if (input <= next.X)
            {
                Vector2 previous = Keys[key - 1];
                float amount = (input - previous.X) / (next.X - previous.X);
                return previous.Y + ((next.Y - previous.Y) * amount);
            }
        }

        return Keys[^1].Y;
    }
}
