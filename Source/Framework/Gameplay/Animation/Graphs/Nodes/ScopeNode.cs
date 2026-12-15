using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>What game code plays into one of the graph's scopes, cross-faded from what played before; the rest pose while nothing plays.</summary>
public sealed class ScopeNode : PoseNode
{
    public string Scope = "";

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            return Array.Empty<GraphPin>();
        }
    }

    protected internal override object? Compile(GraphCompileContext context)
    {
        return context.FindScope(Scope);
    }

    protected internal override void Evaluate(NodeContext context)
    {
        int scope = context.Data<int>();
        context.Instance.SampleScope(scope, context.Output, context.Need);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Scope = reader.ReadString(data, "scope", Scope);
    }
}
