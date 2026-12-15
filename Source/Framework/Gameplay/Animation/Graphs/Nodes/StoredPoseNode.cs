using System;
using System.Collections.Generic;
using System.Text.Json;

using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// The pose game code kept under its name with <see cref="PoseGraphInstance.StorePose"/>, such as the last pose before a
/// ragdoll took over; the rest pose until one is kept.
/// </summary>
public sealed class StoredPoseNode : PoseNode
{
    public string Name = "";

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            return Array.Empty<GraphPin>();
        }
    }

    protected internal override object? Compile(GraphCompileContext context)
    {
        return context.AddStoredPose(Name);
    }

    protected internal override void Evaluate(NodeContext context)
    {
        int slot = context.Data<int>();
        PoseBuffer stored = context.Instance.GetStoredPose(slot);
        context.Output.CopyFrom(stored);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Name = reader.ReadString(data, "name", Name);
    }
}
