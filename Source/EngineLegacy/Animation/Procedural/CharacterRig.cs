using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>
/// A character file's procedural set-up found on the body it is posed on, joints and channels by index: its limbs and their
/// animation-driven targets, its look, its feet, its jiggle chains with their proxies and its impulses. What the file names and
/// the skeleton lacks is left out and listed in <see cref="Problems"/>.
/// </summary>
public sealed class CharacterRig
{
    private readonly Dictionary<string, RigLimb> _limbs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RigDrivenTarget> _driven = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RigImpulse> _impulses = new(StringComparer.Ordinal);
    private readonly List<RigJiggle> _jiggle = [];
    private readonly List<string> _problems = [];

    private CharacterRig(Body body)
    {
        Body = body;
    }

    public Body Body { get; }

    public IReadOnlyDictionary<string, RigLimb> Limbs => _limbs;

    public IReadOnlyDictionary<string, RigDrivenTarget> Driven => _driven;

    public RigLook? Look { get; private set; }

    public RigFeet? Feet { get; private set; }

    public IReadOnlyList<RigJiggle> Jiggle => _jiggle;

    public IReadOnlyDictionary<string, RigImpulse> Impulses => _impulses;

    /// <summary>How the character walks when no tag it holds asks for another style.</summary>
    public LocomotionStyle Style { get; private set; } = new();

    public IReadOnlyList<string> Problems => _problems;

    public static CharacterRig Build(CharacterFile file, Body body)
    {
        CharacterRig rig = new(body);
        rig.AddLimbs(file.Ik);
        rig.AddDriven(file.Ik);
        rig.AddLook(file.Ik.Look);
        rig.AddFeet(file.Ik.Feet);
        rig.AddJiggle(file);
        rig.AddImpulses(file.Impulses);
        rig.Style = file.Style?.Resolve() ?? new LocomotionStyle();
        return rig;
    }

    private Skeleton Skeleton => Body.Skeleton;

    private void AddLimbs(CharacterIk ik)
    {
        foreach ((string name, CharacterLimb limb) in ik.Limbs)
        {
            int[]? joints = FindChain(limb.Root, limb.End);
            if (joints is null)
            {
                _problems.Add($"Limb {name}: {limb.End} is not below {limb.Root}.");
                continue;
            }

            int least = limb.Solver switch
            {
                IkSolver.TwoBone => 3,
                IkSolver.ThreeBone => 4,
                _ => 2,
            };
            if (joints.Length < least)
            {
                _problems.Add($"Limb {name} needs {least} joints, but has {joints.Length}.");
                continue;
            }

            RigLimb found = new(name, joints, limb.Solver, Vector3.UnitZ);
            if (limb.Solver != IkSolver.Chain)
            {
                Vector3 bend = FindRestBend(found.Upper, found.Lower, found.End);
                found = found with { Bend = bend };
            }

            _limbs[name] = found;
        }
    }

    private void AddDriven(CharacterIk ik)
    {
        foreach ((string limb, CharacterDrivenTarget target) in ik.AnimationDriven)
        {
            int joint = Skeleton.Find(target.Target);
            if (!_limbs.ContainsKey(limb) || joint < 0)
            {
                _problems.Add($"Animation-driven {limb}: no limb or no joint {target.Target}.");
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
        List<int> joints = [];
        List<float> shares = [];
        foreach ((string name, float share) in look.Joints)
        {
            int joint = Skeleton.Find(name);
            if (joint < 0)
            {
                _problems.Add($"Look: no joint {name}.");
                continue;
            }

            joints.Add(joint);
            shares.Add(share);
        }

        List<int> eyes = [];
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

        int[] order = [.. Enumerable.Range(0, joints.Count).OrderBy(index => joints[index])];
        int[] sortedJoints = [.. order.Select(index => joints[index])];
        float[] sortedShares = [.. order.Select(index => shares[index])];
        float yaw = float.DegreesToRadians(look.Yaw);
        float pitch = float.DegreesToRadians(look.Pitch);
        Look = new RigLook(sortedJoints, sortedShares, [.. eyes], yaw, pitch);
    }

    private void AddFeet(CharacterFeet feet)
    {
        if (feet.Left.Length == 0 || feet.Right.Length == 0)
        {
            return;
        }

        if (!_limbs.TryGetValue(feet.Left, out RigLimb? left) || !_limbs.TryGetValue(feet.Right, out RigLimb? right))
        {
            _problems.Add($"Feet: no limb {feet.Left} or {feet.Right}.");
            return;
        }

        int pelvis = FindCommonAncestor(left.Root, right.Root);
        RigFeet legs = new(left, right, pelvis, feet.Lock, feet.Align, feet.Pelvis);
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
            _problems.Add($"Feet: no limb {feet.FrontLeft} or {feet.FrontRight}.");
            return legs;
        }

        int chest = FindCommonAncestor(left.Root, right.Root);
        return legs with { FrontLeft = left, FrontRight = right, Chest = chest };
    }

    private void AddJiggle(CharacterFile file)
    {
        Dictionary<string, RigProxy> proxies = new(StringComparer.Ordinal);
        foreach ((string name, CharacterPart part) in file.Parts)
        {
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

        foreach ((string name, CharacterJiggle chain) in file.Jiggle)
        {
            List<int> joints = [];
            foreach (string joint in chain.Joints)
            {
                int index = Skeleton.Find(joint);
                if (index < 0)
                {
                    _problems.Add($"Jiggle {name}: no joint {joint}.");
                    continue;
                }

                joints.Add(index);
            }

            if (joints.Count == 0)
            {
                continue;
            }

            joints.Sort();
            RigProxy[] collides = [.. chain.Collides.Where(proxies.ContainsKey).Select(proxy => proxies[proxy])];
            _jiggle.Add(new RigJiggle(name, [.. joints], chain, collides));
        }
    }

    private void AddImpulses(Dictionary<string, CharacterImpulse> impulses)
    {
        foreach ((string name, CharacterImpulse impulse) in impulses)
        {
            List<int> joints = [];
            List<float> weights = [];
            List<float> delays = [];
            foreach (CharacterImpulseJoint entry in impulse.Joints)
            {
                int joint = Skeleton.Find(entry.Joint);
                if (joint < 0)
                {
                    _problems.Add($"Impulse {name}: no joint {entry.Joint}.");
                    continue;
                }

                joints.Add(joint);
                weights.Add(entry.Weight);
                delays.Add(entry.Delay);
            }

            _impulses[name] = new RigImpulse(name, [.. joints], [.. weights], [.. delays]);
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

        List<int> chain = [last];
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
        return [.. chain];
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
        HashSet<int> above = [];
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
