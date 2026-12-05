using FlickerVoid.Engine.Animation.Procedural;

namespace FlickerVoid.Engine.Animation.Graphs.Nodes;

/// <summary>
/// A pose graph node that changes its pose by the character's procedural set-up (<see cref="NodeContext.Rig"/>), as much as its
/// weight says; it passes its pose on unchanged where the character has no set-up or the weight is 0.
/// </summary>
public abstract class ProceduralNode : PoseNode
{
    protected const int PosePin = 0;

    protected const int WeightPin = 1;

    public float Weight { get; set; } = 1;

    protected override IReadOnlyList<GraphPin> Pins => [GraphPin.Pose("Pose"), GraphPin.Value("Weight", Weight)];

    protected internal override void Update(NodeContext context)
    {
        context.Read(PosePin);
    }

    protected internal sealed override void Evaluate(NodeContext context)
    {
        context.CopyToOutput(PosePin);
        float weight = Math.Clamp(context.Value(WeightPin), 0, 1);
        CharacterRig? rig = context.Rig;
        if (rig is null || weight <= 0)
        {
            return;
        }

        ModelPose model = context.Model;
        model.Read(context.Output);
        Modify(context, rig, model, weight);
    }

    /// <summary>Changes the pose read into <paramref name="model"/>, which writes into the node's output, by a weight above 0 and up to 1.</summary>
    protected abstract void Modify(NodeContext context, CharacterRig rig, ModelPose model, float weight);
}
