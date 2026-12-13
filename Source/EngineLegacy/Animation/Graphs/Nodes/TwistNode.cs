using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Procedural;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>
/// Turns twist joints by a share of another joint's twist from its rest, about the bone the twist runs along, as a forearm's twist
/// joints follow the hand and an upper arm's hold back its roll; a swing of the source turns them not at all.
/// </summary>
public sealed class TwistNode : PoseNode
{
    private const int PosePin = 0;
    private const int WeightPin = 1;

    public float Weight { get; set; } = 1;

    public List<TwistJoint> Joints { get; set; } = [];

    protected override IReadOnlyList<GraphPin> Pins => [GraphPin.Pose("Pose"), GraphPin.Value("Weight", Weight)];

    protected internal override object? Compile(GraphCompileContext context)
    {
        Skeleton skeleton = context.Skeleton;
        ReadOnlySpan<JointTransform> rest = skeleton.RestPose;
        ReadOnlySpan<JointTransform> modelRest = skeleton.ModelRestPose;
        ReadOnlySpan<int> parents = skeleton.Parents;
        Link[] links = new Link[Joints.Count];
        for (int index = 0; index < Joints.Count; index++)
        {
            TwistJoint twist = Joints[index];
            int source = Find(context, twist.Source);
            int joint = Find(context, twist.Joint);
            int parent = parents[source];
            if (parent < 0)
            {
                throw context.Error($"twists from {twist.Source}, which has no parent to twist in.");
            }

            Vector3 axis = rest[source].Translation;
            if (twist.Axis.Length > 0)
            {
                int toward = Find(context, twist.Axis);
                Vector3 bone = modelRest[toward].Translation - modelRest[source].Translation;
                Quaternion back = Quaternion.Conjugate(modelRest[parent].Rotation);
                axis = Vector3.Transform(bone, back);
            }

            if (axis.LengthSquared() < 1e-12f)
            {
                throw context.Error($"twists {twist.Joint} about no axis, as {twist.Source} sits where it is measured from.");
            }

            Vector3 unit = Vector3.Normalize(axis);
            Quaternion jointFrame = Quaternion.Identity;
            int jointParent = parents[joint];
            if (jointParent >= 0)
            {
                jointFrame = modelRest[jointParent].Rotation;
            }

            Quaternion toJoint = Quaternion.Conjugate(jointFrame) * modelRest[parent].Rotation;
            Vector3 jointAxis = Vector3.Transform(unit, toJoint);
            Quaternion restInverse = Quaternion.Conjugate(rest[source].Rotation);
            links[index] = new Link(source, parent, joint, restInverse, unit, Vector3.Normalize(jointAxis), rest[joint].Rotation, twist.Share);
        }

        return links;
    }

    protected internal override void Update(NodeContext context)
    {
        context.Read(PosePin);
    }

    protected internal override void Evaluate(NodeContext context)
    {
        context.CopyToOutput(PosePin);
        Link[] links = context.Data<Link[]>();
        float weight = Math.Clamp(context.Value(WeightPin), 0, 1);
        if (links.Length == 0 || weight <= 0)
        {
            return;
        }

        ModelPose model = context.Model;
        model.Read(context.Output);
        ReadOnlySpan<int> parents = model.Parents;
        foreach (Link link in links)
        {
            Quaternion parent = model.GetRotation(link.Parent);
            Quaternion local = Quaternion.Conjugate(parent) * model.GetRotation(link.Source);
            Quaternion change = local * link.RestInverse;
            float angle = FindTwist(change, link.Axis);
            Quaternion turn = Quaternion.CreateFromAxisAngle(link.JointAxis, angle * link.Share);
            Quaternion wanted = turn * link.JointRest;
            Quaternion frame = Quaternion.Identity;
            int jointParent = parents[link.Joint];
            if (jointParent >= 0)
            {
                frame = model.GetRotation(jointParent);
            }

            Quaternion now = Quaternion.Conjugate(frame) * model.GetRotation(link.Joint);
            Quaternion blended = Quaternion.Slerp(now, wanted, weight);
            model.SetRotation(link.Joint, frame * blended);
        }
    }

    private static int Find(GraphCompileContext context, string name)
    {
        int joint = context.Skeleton.Find(name);
        if (joint < 0)
        {
            throw context.Error($"twists with the joint {name}, which the skeleton hasn't.");
        }

        return joint;
    }

    /// <summary>The angle <paramref name="rotation"/> turns about <paramref name="axis"/>, its swing about any other axis left out.</summary>
    private static float FindTwist(Quaternion rotation, Vector3 axis)
    {
        Vector3 vector = new(rotation.X, rotation.Y, rotation.Z);
        float along = Vector3.Dot(vector, axis);
        float w = rotation.W;
        if (w < 0)
        {
            along = -along;
            w = -w;
        }

        return 2 * MathF.Atan2(along, w);
    }

    private readonly record struct Link(
        int Source, int Parent, int Joint, Quaternion RestInverse, Vector3 Axis, Vector3 JointAxis, Quaternion JointRest, float Share);
}
