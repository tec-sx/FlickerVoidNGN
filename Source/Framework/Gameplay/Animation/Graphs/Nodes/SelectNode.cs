using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// The value of the input at its index, rounded to the nearest and held within its inputs; its inputs are numbered from 0, one per
/// value of its list, which an unlinked input gives.
/// </summary>
public sealed class SelectNode : ValueNode
{
    private const int IndexPin = 0;

    public List<float> Values = new List<float>();

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            GraphPin[] pins = new GraphPin[Values.Count + 1];
            pins[IndexPin] = GraphPin.Value("Index");
            for (int value = 0; value < Values.Count; value++)
            {
                string name = value.ToString(CultureInfo.InvariantCulture);
                pins[value + 1] = GraphPin.Value(name, Values[value]);
            }

            return pins;
        }
    }

    protected internal override object? Compile(GraphCompileContext context)
    {
        if (Values.Count == 0)
        {
            throw context.Error("has no values to pick from.");
        }

        return null;
    }

    protected internal override float Evaluate(NodeContext context)
    {
        float index = context.Value(IndexPin);
        float rounded = MathF.Round(index, MidpointRounding.AwayFromZero);
        float picked = Math.Clamp(rounded, 0, Values.Count - 1);
        return context.Value(1 + (int)picked);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Values = reader.ReadFloatList(data, "values", Values);
    }
}
