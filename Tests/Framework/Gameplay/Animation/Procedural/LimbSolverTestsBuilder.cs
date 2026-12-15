using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Procedural;

/// <summary>
/// Builds a model pose of a chain of joints a metre apart along X from a root at the origin, each the child of the one before,
/// bent a little at the second so the chain bends in the plane of X and Y.
/// </summary>
internal sealed class LimbSolverTestsBuilder
{
    private int _joints = 4;
    private float _bend = 0.3f;

    public LimbSolverTestsBuilder WithJoints(int joints)
    {
        _joints = joints;
        return this;
    }

    public LimbSolverTestsBuilder Straight()
    {
        _bend = 0;
        return this;
    }

    public ModelPose Build()
    {
        string[] names = new string[_joints];
        int[] parents = new int[_joints];
        JointTransform[] rest = new JointTransform[_joints];
        for (int joint = 0; joint < _joints; joint++)
        {
            names[joint] = $"j{joint}";
            parents[joint] = joint - 1;
            Vector3 translation = joint == 0 ? Vector3.Zero : Vector3.UnitX;
            Quaternion rotation = joint == 1 ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, _bend) : Quaternion.Identity;
            rest[joint] = new JointTransform(rotation, translation, Vector3.One);
        }

        Skeleton skeleton = Skeleton.FromRig(names, parents, rest);
        Body body = new(skeleton);
        PoseBuffer pose = body.CreatePose();
        pose.SetPose(rest);
        ModelPose model = new(skeleton);
        model.Read(pose);
        return model;
    }
}
