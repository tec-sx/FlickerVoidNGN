using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>A value game code sets on the character by name, such as its speed; it starts at its default.</summary>
public sealed class ParameterNode : ValueNode
{
    public string Name = "";

    public float Default;

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            return Array.Empty<GraphPin>();
        }
    }

    protected internal override object? Compile(GraphCompileContext context)
    {
        return context.AddParameter(Name, Default);
    }

    protected internal override float Evaluate(NodeContext context)
    {
        int slot = context.Data<int>();
        return context.Parameter(slot);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Name = reader.ReadString(data, "name", Name);
        Default = reader.ReadFloat(data, "default", Default);
    }
}
