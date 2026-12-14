using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;

/// <summary>
/// One frame of a prototype body being posed: each joint's turn in its parent's space and the hips' place, set in the model's
/// space by aiming bones and solving legs, parents first.
/// </summary>
internal sealed class PrototypePose
{
    private readonly PrototypeBody _body;
    private readonly Quaternion[] _local;
    private readonly Vector3[] _translations;

    public PrototypePose(PrototypeBody body)
    {
        _body = body;
        _local = new Quaternion[body.JointCount];
        _translations = new Vector3[body.JointCount];
        for (int joint = 0; joint < body.JointCount; joint++)
        {
            _local[joint] = Quaternion.Identity;
            _translations[joint] = body.Rest[joint];
        }
    }

    public PrototypeBody Body => _body;

    /// <summary>The pose in each joint's parent's space.</summary>
    public JointTransform[] ToLocal()
    {
        JointTransform[] local = new JointTransform[_body.JointCount];
        for (int joint = 0; joint < local.Length; joint++)
        {
            local[joint] = new JointTransform(_local[joint], _translations[joint], Vector3.One);
        }

        return local;
    }

    /// <summary>Moves the joint from its parent by the place given, in the parent's space; only the hips are moved so.</summary>
    public void SetTranslation(int joint, Vector3 translation)
    {
        _translations[joint] = translation;
    }

    public Vector3 GetTranslation(int joint) => _translations[joint];

    /// <summary>Turns the joint in its parent's space.</summary>
    public void SetLocal(int joint, Quaternion rotation)
    {
        _local[joint] = rotation;
    }

    public Quaternion GetModelRotation(int joint)
    {
        Quaternion rotation = Quaternion.Identity;
        for (int current = joint; current >= 0; current = _body.Parents[current])
        {
            rotation = Quaternion.Concatenate(rotation, _local[current]);
        }

        return rotation;
    }

    public Vector3 GetModelPosition(int joint)
    {
        int parent = _body.Parents[joint];
        if (parent < 0)
        {
            return _translations[joint];
        }

        Vector3 parentPosition = GetModelPosition(parent);
        Quaternion parentRotation = GetModelRotation(parent);
        Vector3 offset = Vector3.Transform(_translations[joint], parentRotation);
        return parentPosition + offset;
    }

    /// <summary>Gives the joint the turn in the model's space.</summary>
    public void SetModelRotation(int joint, Quaternion rotation)
    {
        int parent = _body.Parents[joint];
        Quaternion parentRotation = Quaternion.Identity;
        if (parent >= 0)
        {
            parentRotation = GetModelRotation(parent);
        }

        Quaternion inverse = Quaternion.Inverse(parentRotation);
        _local[joint] = Quaternion.Normalize(Quaternion.Concatenate(rotation, inverse));
    }

    /// <summary>Turns the joint the least way so its bone, to <paramref name="child"/>, points along the direction in the model's space.</summary>
    public void Aim(int joint, int child, Vector3 direction)
    {
        Vector3 from = GetModelPosition(joint);
        Vector3 to = GetModelPosition(child);
        Vector3 current = Vector3.Normalize(to - from);
        Vector3 wanted = Vector3.Normalize(direction);
        Quaternion turn = Turn(current, wanted);
        Quaternion model = GetModelRotation(joint);
        Quaternion turned = Quaternion.Concatenate(model, turn);
        SetModelRotation(joint, turned);
    }

    /// <summary>
    /// Bends a two-bone limb (<paramref name="top"/> to <paramref name="middle"/> to <paramref name="end"/>) so its end reaches the
    /// target, bending in the plane across the body the way it bends at rest; a target out of reach is reached for in a straight line.
    /// </summary>
    public void Reach(int top, int middle, int end, Vector3 target)
    {
        float upper = _body.Rest[middle].Length();
        float lower = _body.Rest[end].Length();
        Vector3 start = GetModelPosition(top);
        Vector3 toTarget = target - start;
        float distance = Math.Clamp(toTarget.Length(), Math.Abs(upper - lower) + 1e-4f, upper + lower - 1e-4f);
        Vector3 along = Vector3.Normalize(toTarget);
        float cosine = ((upper * upper) + (distance * distance) - (lower * lower)) / (2 * upper * distance);
        float angle = MathF.Acos(Math.Clamp(cosine, -1, 1)) * BendSign(middle, end);
        Quaternion bend = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle);
        Vector3 toMiddle = Vector3.Transform(along, bend);
        Aim(top, middle, toMiddle);
        Vector3 middlePlace = GetModelPosition(middle);
        Aim(middle, end, target - middlePlace);
    }

    /// <summary>The least turn taking one direction to another.</summary>
    public static Quaternion Turn(Vector3 from, Vector3 to)
    {
        float dot = Vector3.Dot(from, to);
        if (dot > 0.99999f)
        {
            return Quaternion.Identity;
        }

        if (dot < -0.99999f)
        {
            Vector3 axis = Vector3.Cross(Vector3.UnitX, from);
            if (axis.LengthSquared() < 1e-6f)
            {
                axis = Vector3.Cross(Vector3.UnitY, from);
            }

            return Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.PI);
        }

        Vector3 cross = Vector3.Cross(from, to);
        Quaternion turn = new(cross, 1 + dot);
        return Quaternion.Normalize(turn);
    }

    // +1 when the middle joint sits ahead (toward +Z) of the line from top to end at rest, as a knee does; -1 as an elbow.
    private float BendSign(int middle, int end)
    {
        Vector3 toMiddle = _body.Rest[middle];
        Vector3 toEnd = _body.Rest[middle] + _body.Rest[end];
        Vector3 cross = Vector3.Cross(toEnd, toMiddle);
        if (cross.X >= 0)
        {
            return 1;
        }

        return -1;
    }
}
