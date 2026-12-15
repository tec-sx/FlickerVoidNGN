using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Characters;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Traits;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>
/// A character file's procedural set-up found on the body it is posed on, joints and channels by index: its limbs and their
/// animation-driven targets, its look, its feet, its jiggle chains with their proxies, its impulses, and what each trait found
/// from its part of the file. What the file names and the skeleton lacks is left out and listed in <see cref="Problems"/>.
/// </summary>
public sealed class CharacterRig
{
    private readonly Dictionary<string, RigLimb> _limbs = new Dictionary<string, RigLimb>(StringComparer.Ordinal);
    private readonly Dictionary<string, RigDrivenTarget> _driven = new Dictionary<string, RigDrivenTarget>(StringComparer.Ordinal);
    private readonly Dictionary<string, RigImpulse> _impulses = new Dictionary<string, RigImpulse>(StringComparer.Ordinal);
    private readonly List<RigJiggle> _jiggle = new List<RigJiggle>();
    private readonly List<string> _problems = new List<string>();
    private object?[] _traits = Array.Empty<object?>();

    private CharacterRig(Body body)
    {
        Body = body;
    }

    public readonly Body Body;

    public IReadOnlyDictionary<string, RigLimb> Limbs => _limbs;

    public IReadOnlyDictionary<string, RigDrivenTarget> Driven => _driven;

    public RigLook? Look { get; private set; }

    public RigFeet? Feet { get; private set; }

    public IReadOnlyList<RigJiggle> Jiggle => _jiggle;

    public IReadOnlyDictionary<string, RigImpulse> Impulses => _impulses;

    /// <summary>How the character walks when no tag it holds asks for another style.</summary>
    public LocomotionStyle Style { get; private set; } = new LocomotionStyle();

    public IReadOnlyList<string> Problems => _problems;

    /// <summary>What the trait at the slot found on the body from its part of the file; null for nothing.</summary>
    public object? GetTrait(int slot)
    {
        if ((uint)slot < (uint)_traits.Length)
        {
            return _traits[slot];
        }

        return null;
    }

    /// <summary>Tells of something the file names that the body lacks, as a trait finds it; logged the first time the rig is found.</summary>
    public void AddProblem(string problem)
    {
        _problems.Add(problem);
    }

    public static CharacterRig Build(CharacterFile file, Body body)
    {
        return Build(file, body, Array.Empty<AnimationTrait>());
    }

    /// <summary>The file's set-up on the body, each of the traits building from its part of the file after the file's own blocks are found.</summary>
    public static CharacterRig Build(CharacterFile file, Body body, IReadOnlyList<AnimationTrait> traits)
    {
        CharacterRig rig = new CharacterRig(body);
        rig.AddLimbs(file.Ik);
        rig.AddDriven(file.Ik);
        rig.AddLook(file.Ik.Look);
        rig.AddFeet(file.Ik.Feet);
        rig.AddJiggle(file);
        rig.AddImpulses(file.Impulses);
        rig.Style = file.Style?.Resolve() ?? new LocomotionStyle();
        rig.AddTraits(file, traits);
        return rig;
    }

    private void AddTraits(CharacterFile file, IReadOnlyList<AnimationTrait> traits)
    {
        if (traits.Count == 0)
        {
            return;
        }

        int size = 0;
        for (int index = 0; index < traits.Count; index++)
        {
            size = Math.Max(size, traits[index].Slot + 1);
        }

        _traits = new object?[size];
        for (int index = 0; index < traits.Count; index++)
        {
            AnimationTrait trait = traits[index];
            object? part = file.GetTrait(trait.Slot);
            if (part is not null)
            {
                _traits[trait.Slot] = trait.Build(part, this);
            }
        }
    }

    private Skeleton Skeleton
    {
        get
        {
            return Body.Skeleton;
        }
    }

    private void AddLimbs(CharacterIk ik)
    {
        foreach (KeyValuePair<string, CharacterLimb> pair in ik.Limbs)
        {
            string name = pair.Key;
            CharacterLimb limb = pair.Value;
            int[]? joints = FindChain(limb.Root, limb.End);
            if (joints is null)
            {
                _problems.Add("Limb " + name + ": " + limb.End + " is not below " + limb.Root + ".");
                continue;
            }

            int least;
            switch (limb.Solver)
            {
                case IkSolver.TwoBone:
                    least = 3;
                    break;
                case IkSolver.ThreeBone:
                    least = 4;
                    break;
                default:
                    least = 2;
                    break;
            }
            if (joints.Length < least)
            {
                _problems.Add("Limb " + name + " needs " + least + " joints, but has " + joints.Length + ".");
                continue;
            }

            RigLimb found = new RigLimb(name, joints, limb.Solver, Vector3.UnitZ);
            if (limb.Solver != IkSolver.Chain)
            {
                Vector3 bend = FindRestBend(found.Upper, found.Lower, found.End);
                found = new RigLimb(name, joints, limb.Solver, bend);
            }

            _limbs[name] = found;
        }
    }

    private void AddDriven(CharacterIk ik)
    {
        foreach (KeyValuePair<string, CharacterDrivenTarget> pair in ik.AnimationDriven)
        {
            string limb = pair.Key;
            CharacterDrivenTarget target = pair.Value;
            int joint = Skeleton.Find(target.Target);
            if (!_limbs.ContainsKey(limb) || joint < 0)
            {
                _problems.Add("Animation-driven " + limb + ": no limb or no joint " + target.Target + ".");
                continue;
            }

            int weightJoint = -1;
            int weightChannel = -1;
            if (target.WeightFrom == DrivenWeight.Joint)
            {
                weightJoint = Skeleton.Find(target.Weight);
            }
            else
            {
                weightChannel = Body.FindChannel(target.Weight);
            }

            _driven[limb] = new RigDrivenTarget(joint, target.WeightFrom, weightJoint, weightChannel);
        }
    }

    private void AddLook(CharacterLook look)
    {
        List<int> joints = new List<int>();
        List<float> shares = new List<float>();
        foreach (KeyValuePair<string, float> pair in look.Joints)
        {
            string name = pair.Key;
            float share = pair.Value;
            int joint = Skeleton.Find(name);
            if (joint < 0)
            {
                _problems.Add("Look: no joint " + name + ".");
                continue;
            }

            joints.Add(joint);
            shares.Add(share);
        }

        List<int> eyes = new List<int>();
        foreach (string name in look.Eyes)
        {
            int eye = Skeleton.Find(name);
            if (eye >= 0)
            {
                eyes.Add(eye);
            }
        }

        if (joints.Count == 0 && eyes.Count == 0)
        {
            return;
        }

        int[] sortedJoints = new int[joints.Count];
        float[] sortedShares = new float[joints.Count];
        for (int index = 0; index < joints.Count; index++)
        {
            int at = index;
            while (at > 0 && sortedJoints[at - 1] > joints[index])
            {
                sortedJoints[at] = sortedJoints[at - 1];
                sortedShares[at] = sortedShares[at - 1];
                at--;
            }

            sortedJoints[at] = joints[index];
            sortedShares[at] = shares[index];
        }

        float yaw = float.DegreesToRadians(look.Yaw);
        float pitch = float.DegreesToRadians(look.Pitch);
        Look = new RigLook(sortedJoints, sortedShares, eyes.ToArray(), yaw, pitch);
    }

    private void AddFeet(CharacterFeet feet)
    {
        if (feet.Left.Length == 0 || feet.Right.Length == 0)
        {
            return;
        }

        if (!_limbs.TryGetValue(feet.Left, out RigLimb? left) || !_limbs.TryGetValue(feet.Right, out RigLimb? right))
        {
            _problems.Add("Feet: no limb " + feet.Left + " or " + feet.Right + ".");
            return;
        }

        int pelvis = FindCommonAncestor(left.Root, right.Root);
        RigFeet legs = new RigFeet(left, right, pelvis, feet.Lock, feet.Align, feet.Pelvis);
        Feet = AddForelegs(legs, feet);
    }

    /// <summary>The feet with a four-legged character's forelegs, when the file names both and the skeleton has them.</summary>
    private RigFeet AddForelegs(RigFeet legs, CharacterFeet feet)
    {
        if (feet.FrontLeft.Length == 0 || feet.FrontRight.Length == 0)
        {
            return legs;
        }

        if (!_limbs.TryGetValue(feet.FrontLeft, out RigLimb? left) || !_limbs.TryGetValue(feet.FrontRight, out RigLimb? right))
        {
            _problems.Add("Feet: no limb " + feet.FrontLeft + " or " + feet.FrontRight + ".");
            return legs;
        }

        int chest = FindCommonAncestor(left.Root, right.Root);
        legs.FrontLeft = left;
        legs.FrontRight = right;
        legs.Chest = chest;
        return legs;
    }

    private void AddJiggle(CharacterFile file)
    {
        Dictionary<string, RigProxy> proxies = new Dictionary<string, RigProxy>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, CharacterPart> pair in file.Parts)
        {
            string name = pair.Key;
            CharacterPart part = pair.Value;
            if (part.Kind != CharacterPartKind.Proxy)
            {
                continue;
            }

            int joint = Skeleton.Find(part.Joint);
            if (joint >= 0)
            {
                proxies[name] = new RigProxy(name, joint, part.Offset, part.Rotation, part.Shape, part.Radius, part.Length);
            }
        }

        foreach (KeyValuePair<string, CharacterJiggle> pair in file.Jiggle)
        {
            string name = pair.Key;
            CharacterJiggle chain = pair.Value;
            List<int> joints = new List<int>();
            foreach (string joint in chain.Joints)
            {
                int index = Skeleton.Find(joint);
                if (index < 0)
                {
                    _problems.Add("Jiggle " + name + ": no joint " + joint + ".");
                    continue;
                }

                joints.Add(index);
            }

            if (joints.Count == 0)
            {
                continue;
            }

            joints.Sort();
            List<RigProxy> collides = new List<RigProxy>();
            foreach (string proxy in chain.Collides)
            {
                if (proxies.TryGetValue(proxy, out RigProxy? found))
                {
                    collides.Add(found);
                }
            }

            _jiggle.Add(new RigJiggle(name, joints.ToArray(), chain, collides.ToArray()));
        }
    }

    private void AddImpulses(Dictionary<string, CharacterImpulse> impulses)
    {
        foreach (KeyValuePair<string, CharacterImpulse> pair in impulses)
        {
            string name = pair.Key;
            CharacterImpulse impulse = pair.Value;
            List<int> joints = new List<int>();
            List<float> weights = new List<float>();
            List<float> delays = new List<float>();
            foreach (CharacterImpulseJoint entry in impulse.Joints)
            {
                int joint = Skeleton.Find(entry.Joint);
                if (joint < 0)
                {
                    _problems.Add("Impulse " + name + ": no joint " + entry.Joint + ".");
                    continue;
                }

                joints.Add(joint);
                weights.Add(entry.Weight);
                delays.Add(entry.Delay);
            }

            _impulses[name] = new RigImpulse(name, joints.ToArray(), weights.ToArray(), delays.ToArray());
        }
    }

    /// <summary>The joints from <paramref name="root"/> down to <paramref name="end"/>; null when the end is not below the root.</summary>
    private int[]? FindChain(string root, string end)
    {
        int first = Skeleton.Find(root);
        int last = Skeleton.Find(end);
        if (first < 0 || last < 0)
        {
            return null;
        }

        List<int> chain = new List<int>();
        chain.Add(last);
        int joint = last;
        while (joint != first)
        {
            joint = Skeleton.Parents[joint];
            if (joint < 0)
            {
                return null;
            }

            chain.Add(joint);
        }

        chain.Reverse();
        return chain.ToArray();
    }

    /// <summary>The way the limb's lower joint stands off the line from its upper joint to its end at rest, in the skeleton's space.</summary>
    private Vector3 FindRestBend(int upper, int lower, int last)
    {
        ReadOnlySpan<JointTransform> rest = Skeleton.ModelRestPose;
        Vector3 root = rest[upper].Translation;
        Vector3 middle = rest[lower].Translation;
        Vector3 end = rest[last].Translation;
        Vector3 along = end - root;
        Vector3 off = middle - root;
        if (along.LengthSquared() > 1e-10f)
        {
            Vector3 direction = Vector3.Normalize(along);
            off -= direction * Vector3.Dot(off, direction);
        }

        if (off.LengthSquared() < 1e-10f)
        {
            return Vector3.UnitZ;
        }

        return Vector3.Normalize(off);
    }

    private int FindCommonAncestor(int first, int second)
    {
        HashSet<int> above = new HashSet<int>();
        int joint = first;
        while (joint >= 0)
        {
            above.Add(joint);
            joint = Skeleton.Parents[joint];
        }

        joint = second;
        while (joint >= 0 && !above.Contains(joint))
        {
            joint = Skeleton.Parents[joint];
        }

        return joint;
    }
}
