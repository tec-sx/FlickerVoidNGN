using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Poses;

/// <summary>
/// Mirrors poses of one skeleton across its mirror plane: each joint takes its counterpart's turn and move away from the rest
/// pose, reflected in the skeleton's space, so rigs whose joints aren't lined up with the axes mirror too.
/// </summary>
public sealed class PoseMirror
{
    private readonly int[] _counterparts;
    private readonly JointTransform[] _rest;
    private readonly Quaternion[] _models;
    private readonly Quaternion[] _parents;
    private readonly MirrorAxis _axis;

    public PoseMirror(Skeleton skeleton)
    {
        int count = skeleton.JointCount;
        _counterparts = skeleton.Mirror.ToArray();
        _rest = skeleton.RestPose.ToArray();
        _axis = skeleton.MirrorAxis;
        _models = new Quaternion[count];
        _parents = new Quaternion[count];
        ReadOnlySpan<JointTransform> model = skeleton.ModelRestPose;
        for (int joint = 0; joint < count; joint++)
        {
            _models[joint] = model[joint].Rotation;
            int parent = skeleton.Parents[joint];
            _parents[joint] = parent < 0 ? Quaternion.Identity : model[parent].Rotation;
        }
    }

    /// <summary>Each joint's counterpart, whose motion it takes in the mirror image.</summary>
    public ReadOnlySpan<int> Counterparts => _counterparts;

    /// <summary>Writes the mirror image of <paramref name="pose"/> into <paramref name="output"/>, which must be another buffer.</summary>
    public void Mirror(PoseBuffer pose, PoseBuffer output)
    {
        if (ReferenceEquals(pose, output))
        {
            throw new ArgumentException("A pose can't be mirrored into itself.", nameof(output));
        }

        for (int joint = 0; joint < _counterparts.Length; joint++)
        {
            int target = _counterparts[joint];
            JointTransform source = pose.GetJoint(joint);
            JointTransform rest = _rest[joint];
            JointTransform targetRest = _rest[target];

            Quaternion turn = Quaternion.Conjugate(rest.Rotation) * source.Rotation;
            Quaternion inModel = _models[joint] * turn * Quaternion.Conjugate(_models[joint]);
            Quaternion reflected = Reflect(inModel);
            Quaternion targetTurn = Quaternion.Conjugate(_models[target]) * reflected * _models[target];
            Quaternion rotation = targetRest.Rotation * targetTurn;

            Vector3 move = source.Translation - rest.Translation;
            Vector3 moveInModel = Vector3.Transform(move, _parents[joint]);
            Vector3 reflectedMove = Reflect(moveInModel);
            Quaternion targetParent = Quaternion.Conjugate(_parents[target]);
            Vector3 targetMove = Vector3.Transform(reflectedMove, targetParent);
            Vector3 translation = targetRest.Translation + targetMove;

            JointTransform mirrored = new(rotation, translation, source.Scale);
            output.SetJoint(target, mirrored);
        }

        pose.Channels.CopyTo(output.Channels);
    }

    private Quaternion Reflect(Quaternion rotation)
    {
        return _axis switch
        {
            MirrorAxis.X => new Quaternion(rotation.X, -rotation.Y, -rotation.Z, rotation.W),
            MirrorAxis.Y => new Quaternion(-rotation.X, rotation.Y, -rotation.Z, rotation.W),
            _ => new Quaternion(-rotation.X, -rotation.Y, rotation.Z, rotation.W),
        };
    }

    private Vector3 Reflect(Vector3 move)
    {
        return _axis switch
        {
            MirrorAxis.X => move with { X = -move.X },
            MirrorAxis.Y => move with { Y = -move.Y },
            _ => move with { Z = -move.Z },
        };
    }
}
