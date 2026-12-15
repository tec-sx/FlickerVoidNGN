using System;
using System.Collections.Generic;
using System.Text.Json;

using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// A pose graph node that changes its pose by the character's procedural set-up (<see cref="NodeContext.Rig"/>), as much as its
/// weight says, on the joints of its mask; it passes its pose on unchanged where the character has no set-up, the weight is 0, the
/// character is farther than its farthest level of detail, or off screen when it skips there.
/// </summary>
public abstract class ProceduralNode : PoseNode
{
    protected const int PosePin = 0;

    protected const int WeightPin = 1;

    public float Weight = 1;

    /// <summary>The skeleton's mask of the joints it may change, by name; empty lets it change any.</summary>
    public string Mask = "";

    /// <summary>The farthest level of detail it runs at, 0 the nearest.</summary>
    public int FarthestLod = PoseGraph.LodCount - 1;

    /// <summary>Whether it passes its pose on unchanged while the character is off screen.</summary>
    public bool SkipOffScreen;

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            return new GraphPin[] { GraphPin.Pose("Pose"), GraphPin.Value("Weight", Weight) };
        }
    }

    /// <summary>A masked node blends its change with its input, so it keeps its input apart.</summary>
    protected internal override bool CanWriteInPlace
    {
        get
        {
            return Mask.Length == 0;
        }
    }

    protected internal sealed override object? Compile(GraphCompileContext context)
    {
        float[]? mask = null;
        if (Mask.Length > 0)
        {
            mask = context.FindMask(Mask);
        }

        object? inner = CompileModify(context);
        return new ProceduralData(mask, inner);
    }

    /// <summary>Whether it changes the pose on this frame, by the character's level of detail and whether it is on screen.</summary>
    public bool RunsAt(int lod, bool onScreen)
    {
        return lod <= FarthestLod && (onScreen || !SkipOffScreen);
    }

    protected internal override void Update(NodeContext context)
    {
        context.Read(PosePin);
    }

    protected internal sealed override void Evaluate(NodeContext context)
    {
        context.CopyToOutput(PosePin);
        float weight = Math.Clamp(context.Value(WeightPin), 0, 1);
        CharacterRig? rig = context.Rig;
        if (rig is null || weight <= 0 || !RunsAt(context.Lod, context.OnScreen))
        {
            return;
        }

        ModelPose model = context.Model;
        model.Read(context.Output);
        Modify(context, rig, model, weight);
        float[]? mask = context.Data<ProceduralData>().Mask;
        if (mask is not null)
        {
            PoseMath.BlendMasked(context.Pose(PosePin), context.Output, 1, mask, context.Output);
        }
    }

    /// <summary>Whether the node changed the pose on the last frame, so its own readings mean something.</summary>
    protected bool Changed(NodeContext context)
    {
        float weight = Math.Clamp(context.Value(WeightPin), 0, 1);
        return context.Rig is not null && weight > 0 && RunsAt(context.Lod, context.OnScreen);
    }

    /// <summary>Finds what the node's kind reads from its graph's body and assets, as <see cref="GraphNode.Compile"/> does; read back with <see cref="ModifyData{T}"/>.</summary>
    protected virtual object? CompileModify(GraphCompileContext context)
    {
        return null;
    }

    /// <summary>What <see cref="CompileModify"/> found.</summary>
    protected static T ModifyData<T>(NodeContext context)
    {
        return (T)context.Data<ProceduralData>().Inner!;
    }

    /// <summary>Changes the pose read into <paramref name="model"/>, which writes into the node's output, by a weight above 0 and up to 1.</summary>
    protected abstract void Modify(NodeContext context, CharacterRig rig, ModelPose model, float weight);

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Weight = reader.ReadFloat(data, "weight", Weight);
        Mask = reader.ReadString(data, "mask", Mask);
        FarthestLod = reader.ReadInt(data, "farthestLod", FarthestLod);
        SkipOffScreen = reader.ReadBool(data, "skipOffScreen", SkipOffScreen);
    }
}
