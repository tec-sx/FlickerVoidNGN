using Straylight.Editor.Assets.Characters;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Editor.Core.Characters;

/// <summary>Finds the joints a <see cref="CharacterLight"/> lights, and the light a joint belongs to.</summary>
public static class CharacterLights
{
    /// <summary>The joints lit, in skeleton order: a limb's from its root to its end, a chain's and an impulse's, the look's, the feet's limbs.</summary>
    public static IReadOnlyList<int> FindJoints(CharacterLight light, CharacterFile file, Skeleton skeleton)
    {
        SortedSet<int> joints = [];
        switch (light.Section)
        {
            case CharacterSetupSection.Limbs:
                foreach ((string name, ActorLimb limb) in file.Ik.Limbs)
                {
                    if (light.Covers(name))
                    {
                        joints.UnionWith(FindChain(skeleton, limb.Root, limb.End));
                    }
                }

                break;
            case CharacterSetupSection.Look:
                AddNamed(joints, skeleton, file.Ik.Look.Joints.Keys);
                AddNamed(joints, skeleton, file.Ik.Look.Eyes);
                break;
            case CharacterSetupSection.Feet:
                CharacterFeet feet = file.Ik.Feet;
                foreach (string leg in (string[])[feet.Left, feet.Right, feet.FrontLeft, feet.FrontRight])
                {
                    if (file.Ik.Limbs.TryGetValue(leg, out ActorLimb? limb))
                    {
                        joints.UnionWith(FindChain(skeleton, limb.Root, limb.End));
                    }
                }

                break;
            case CharacterSetupSection.Chains:
                foreach ((string name, ActorJiggle chain) in file.Jiggle)
                {
                    if (light.Covers(name))
                    {
                        AddNamed(joints, skeleton, chain.Joints);
                    }
                }

                break;
            case CharacterSetupSection.Impulses:
                foreach ((string name, ActorImpulse impulse) in file.Impulses)
                {
                    if (light.Covers(name))
                    {
                        AddNamed(joints, skeleton, impulse.Joints.Select(static joint => joint.Joint));
                    }
                }

                break;
            default:
                break;
        }

        return [.. joints];
    }

    /// <summary>The light of what the joint belongs to: a jiggle chain first, then a limb, then the look, then an impulse; null for none.</summary>
    public static CharacterLight? FindAt(CharacterFile file, Skeleton skeleton, string joint)
    {
        foreach ((string name, ActorJiggle chain) in file.Jiggle)
        {
            if (chain.Joints.Contains(joint, StringComparer.Ordinal))
            {
                return new CharacterLight(CharacterSetupSection.Chains, [name]);
            }
        }

        int index = skeleton.Find(joint);
        foreach ((string name, ActorLimb limb) in file.Ik.Limbs)
        {
            if (index >= 0 && FindChain(skeleton, limb.Root, limb.End).Contains(index))
            {
                return new CharacterLight(CharacterSetupSection.Limbs, [name]);
            }
        }

        ActorLook look = file.Ik.Look;
        if (look.Joints.ContainsKey(joint) || look.Eyes.Contains(joint, StringComparer.Ordinal))
        {
            return new CharacterLight(CharacterSetupSection.Look, []);
        }

        foreach ((string name, ActorImpulse impulse) in file.Impulses)
        {
            if (impulse.Joints.Any(named => named.Joint == joint))
            {
                return new CharacterLight(CharacterSetupSection.Impulses, [name]);
            }
        }

        return null;
    }

    /// <summary>The joints from the root down to the end, in that order; empty when the end does not hang under the root.</summary>
    public static List<int> FindChain(Skeleton skeleton, string root, string end)
    {
        List<int> chain = [];
        int top = skeleton.Find(root);
        int joint = skeleton.Find(end);
        while (joint >= 0)
        {
            chain.Add(joint);
            if (joint == top)
            {
                chain.Reverse();
                return chain;
            }

            joint = skeleton.Parents[joint];
        }

        return [];
    }

    private static void AddNamed(SortedSet<int> joints, Skeleton skeleton, IEnumerable<string> names)
    {
        foreach (string name in names)
        {
            int joint = skeleton.Find(name);
            if (joint >= 0)
            {
                joints.Add(joint);
            }
        }
    }
}
