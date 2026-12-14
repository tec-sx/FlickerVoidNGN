using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>The joints a skeleton's mask holds: its single joints, and its branches with every joint under them.</summary>
public static class SkeletonMasks
{
    public static void AddJoints(SkeletonFile skeleton, SkeletonFileMask mask, HashSet<string> joints)
    {
        joints.UnionWith(mask.Joints.Keys);
        HashSet<string> branches = [.. mask.Branches.Keys];
        foreach (SkeletonFileJoint joint in skeleton.Joints)
        {
            // Joints come after their parents, so a branch's joints are found in one pass.
            if (branches.Contains(joint.Name) || (joint.Parent is { } parent && branches.Contains(parent)))
            {
                branches.Add(joint.Name);
                joints.Add(joint.Name);
            }
        }
    }
}
