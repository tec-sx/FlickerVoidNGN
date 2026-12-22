using System;
using System.Collections.Generic;
using System.IO;
using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>
/// The joints an actor's poses and clips are made of, each after its parent, with their rest pose, named masks, mirror
/// pairs and the joints whose translations clips move. Read from a <see cref="SkeletonFile"/> or made from a model's rig;
/// shared by every actor on it.
/// </summary>
public sealed class Skeleton
{
    private static readonly string[] LeftEndings = new string[] { "_l", "_L", ".l", ".L" };
    private static readonly string[] RightEndings = new string[] { "_r", "_R", ".r", ".R" };
    private static readonly string[] LeftInfixes = new string[] { "_l_", "_L_", "Left" };
    private static readonly string[] RightInfixes = new string[] { "_r_", "_R_", "Right" };

    private readonly string[] _names;
    private readonly int[] _parents;
    private readonly JointTransform[] _restPose;
    private readonly JointTransform[] _modelRestPose;
    private readonly int[] _mirror;
    private readonly bool[] _translated;
    private readonly Dictionary<string, int> _indices;
    private readonly Dictionary<string, JointMask> _masks;

    private Skeleton(string[] names, int[] parents, JointTransform[] restPose, Dictionary<string, int> indices)
    {
        _names = names;
        _parents = parents;
        _restPose = restPose;
        _indices = indices;
        _modelRestPose = new JointTransform[names.Length];
        for (int joint = 0; joint < names.Length; joint++)
        {
            int parent = parents[joint];
            if (parent < 0)
            {
                _modelRestPose[joint] = restPose[joint];
            }
            else
            {
                _modelRestPose[joint] = JointTransform.Combine(_modelRestPose[parent], restPose[joint]);
            }
        }

        _mirror = new int[names.Length];
        _translated = new bool[names.Length];
        _masks = new Dictionary<string, JointMask>(StringComparer.Ordinal);
    }

    public int JointCount
    {
        get
        {
            return _names.Length;
        }
    }

    public IReadOnlyList<string> Names => _names;

    /// <summary>Each joint's parent, -1 for a root; always before the joint.</summary>
    public ReadOnlySpan<int> Parents => _parents;

    /// <summary>Each joint's rest place in its parent.</summary>
    public ReadOnlySpan<JointTransform> RestPose => _restPose;

    /// <summary>Each joint's rest place in the skeleton's space.</summary>
    public ReadOnlySpan<JointTransform> ModelRestPose => _modelRestPose;

    /// <summary>Each joint's counterpart on the other side, itself for joints on the mirror plane.</summary>
    public ReadOnlySpan<int> Mirror => _mirror;

    public MirrorAxis MirrorAxis { get; private set; }

    public IReadOnlyDictionary<string, JointMask> Masks => _masks;

    /// <summary>The joint's index, or -1 when the skeleton has no joint of that name.</summary>
    public int Find(string name)
    {
        return _indices.GetValueOrDefault(name, -1);
    }

    /// <summary>Whether clips move the joint's translation, rather than keeping the actor's own bone length.</summary>
    public bool IsTranslated(int joint)
    {
        return _translated[joint];
    }

    /// <summary>The mask of that name, or null.</summary>
    public JointMask? FindMask(string name)
    {
        return _masks.GetValueOrDefault(name);
    }

    /// <summary>The names of the joints the mask of that name weighs at all, as a compression preset's masks give their joints; none for an unknown mask.</summary>
    public IReadOnlyCollection<string> FindMaskJoints(string mask)
    {
        JointMask? found = FindMask(mask);
        if (found is null)
        {
            return Array.Empty<string>();
        }

        List<string> joints = new List<string>();
        for (int joint = 0; joint < JointCount; joint++)
        {
            if (found[joint] > 0)
            {
                joints.Add(Names[joint]);
            }
        }

        return joints;
    }

    /// <summary>
    /// The joint whose rest height measures a body, so clips scale onto taller or shorter ones: the hips (the Mannequin's
    /// <c>pelvis</c>, Mixamo's <c>Hips</c>) when there are some, else the root's first child, else the root.
    /// </summary>
    public static int FindHeightJoint(IReadOnlyList<string> names, ReadOnlySpan<int> parents)
    {
        for (int joint = 0; joint < names.Count; joint++)
        {
            if (names[joint] is "pelvis" or "Hips")
            {
                return joint;
            }
        }

        for (int joint = 1; joint < names.Count; joint++)
        {
            if (parents[joint] == 0)
            {
                return joint;
            }
        }

        return 0;
    }

    /// <summary>Reads a skeleton file; a joint before its parent, an unknown or repeated name throws <see cref="InvalidDataException"/>.</summary>
    public static Skeleton FromFile(SkeletonFile file)
    {
        string[] names = new string[file.Joints.Count];
        int[] parents = new int[names.Length];
        JointTransform[] restPose = new JointTransform[names.Length];
        Dictionary<string, int> indices = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int joint = 0; joint < names.Length; joint++)
        {
            SkeletonFileJoint entry = file.Joints[joint];
            if (!indices.TryAdd(entry.Name, joint))
            {
                throw new InvalidDataException("The skeleton names the joint " + entry.Name + " twice.");
            }

            names[joint] = entry.Name;
            parents[joint] = FindParent(entry, indices, joint);
            restPose[joint] = new JointTransform(entry.Rotation, entry.Translation, entry.Scale);
        }

        Skeleton skeleton = new Skeleton(names, parents, restPose, indices);
        skeleton.SetMirror(file.Mirror.Axis, file.Mirror.Pairs);
        skeleton.SetTranslated(file.Translated);
        foreach (KeyValuePair<string, SkeletonFileMask> pair in file.Masks)
        {
            string name = pair.Key;
            SkeletonFileMask mask = pair.Value;
            float[] weights = skeleton.WeighMask(name, mask);
            skeleton._masks.Add(name, new JointMask(name, weights));
        }

        return skeleton;
    }

    /// <summary>
    /// A skeleton of a model's own rig: its joints, each after its parent, mirrored by their names. Every joint is translated, as
    /// the rig's own clips were made for its bones.
    /// </summary>
    public static Skeleton FromRig(IReadOnlyList<string> names, IReadOnlyList<int> parents, IReadOnlyList<JointTransform> restPose)
    {
        SkeletonFile file = new SkeletonFile();
        file.Translated = new List<string> { "*" };
        for (int joint = 0; joint < names.Count; joint++)
        {
            int parent = parents[joint];
            string? parentName = parent < 0 ? null : names[parent];
            JointTransform rest = restPose[joint];
            SkeletonFileJoint entry = new SkeletonFileJoint();
            entry.Name = names[joint];
            entry.Parent = parentName;
            entry.Rotation = rest.Rotation;
            entry.Translation = rest.Translation;
            entry.Scale = rest.Scale;
            file.Joints.Add(entry);
        }

        return FromFile(file);
    }

    private static int FindParent(SkeletonFileJoint entry, Dictionary<string, int> indices, int joint)
    {
        if (entry.Parent is null)
        {
            return -1;
        }

        int parent;
        if (!indices.TryGetValue(entry.Parent, out parent) || parent == joint)
        {
            throw new InvalidDataException("The joint " + entry.Name + " names the parent " + entry.Parent + ", which isn't a joint listed before it.");
        }

        return parent;
    }

    private void SetMirror(MirrorAxis axis, Dictionary<string, string> pairs)
    {
        MirrorAxis = axis;
        for (int joint = 0; joint < _names.Length; joint++)
        {
            _mirror[joint] = FindCounterpart(_names[joint]);
        }

        foreach (KeyValuePair<string, string> pair in pairs)
        {
            string left = pair.Key;
            string right = pair.Value;
            int first = RequireJoint(left, "mirror pairs");
            int second = RequireJoint(right, "mirror pairs");
            Unpair(first);
            Unpair(second);
            _mirror[first] = second;
            _mirror[second] = first;
        }
    }

    /// <summary>Leaves the joint's counterpart by its name mirroring itself, so a pair given by hand takes its place on both sides.</summary>
    private void Unpair(int joint)
    {
        int counterpart = _mirror[joint];
        _mirror[counterpart] = counterpart;
        _mirror[joint] = joint;
    }

    private int FindCounterpart(string name)
    {
        for (int ending = 0; ending < LeftEndings.Length; ending++)
        {
            string left = LeftEndings[ending];
            string right = RightEndings[ending];
            if (name.EndsWith(left, StringComparison.Ordinal))
            {
                string other = string.Concat(name.AsSpan(0, name.Length - left.Length), right);
                return FindOrSelf(other, name);
            }

            if (name.EndsWith(right, StringComparison.Ordinal))
            {
                string other = string.Concat(name.AsSpan(0, name.Length - right.Length), left);
                return FindOrSelf(other, name);
            }
        }

        for (int infix = 0; infix < LeftInfixes.Length; infix++)
        {
            string left = LeftInfixes[infix];
            string right = RightInfixes[infix];
            int leftAt = name.IndexOf(left, StringComparison.Ordinal);
            if (leftAt >= 0)
            {
                string other = string.Concat(name.AsSpan(0, leftAt), right, name.AsSpan(leftAt + left.Length));
                return FindOrSelf(other, name);
            }

            int rightAt = name.IndexOf(right, StringComparison.Ordinal);
            if (rightAt >= 0)
            {
                string other = string.Concat(name.AsSpan(0, rightAt), left, name.AsSpan(rightAt + right.Length));
                return FindOrSelf(other, name);
            }
        }

        return Find(name);
    }

    private int FindOrSelf(string other, string name)
    {
        int found = Find(other);
        if (found >= 0)
        {
            return found;
        }

        return Find(name);
    }

    private void SetTranslated(List<string> patterns)
    {
        for (int joint = 0; joint < _names.Length; joint++)
        {
            string name = _names[joint];
            bool translated = false;
            for (int i = 0; i < patterns.Count; i++)
            {
                if (Matches(patterns[i], name))
                {
                    translated = true;
                    break;
                }
            }

            _translated[joint] = translated;
        }
    }

    /// <summary>Whether the name matches the pattern, where <c>*</c> stands for any letters, none included.</summary>
    private static bool Matches(ReadOnlySpan<char> pattern, ReadOnlySpan<char> name)
    {
        int star = pattern.IndexOf('*');
        if (star < 0)
        {
            return pattern.SequenceEqual(name);
        }

        if (!name.StartsWith(pattern.Slice(0, star)))
        {
            return false;
        }

        ReadOnlySpan<char> rest = pattern.Slice(star + 1);
        for (int start = star; start <= name.Length; start++)
        {
            if (Matches(rest, name.Slice(start)))
            {
                return true;
            }
        }

        return false;
    }

    private float[] WeighMask(string mask, SkeletonFileMask entry)
    {
        float[] branches = new float[_names.Length];
        bool[] named = new bool[_names.Length];
        int padded = PoseBuffer.Pad(_names.Length);
        foreach (KeyValuePair<string, float> pair in entry.Branches)
        {
            string joint = pair.Key;
            float weight = pair.Value;
            int index = RequireJoint(joint, "mask " + mask);
            branches[index] = weight;
            named[index] = true;
        }

        float[] weights = new float[padded];
        for (int joint = 0; joint < _names.Length; joint++)
        {
            int parent = _parents[joint];
            if (!named[joint] && parent >= 0)
            {
                branches[joint] = branches[parent];
            }

            weights[joint] = branches[joint];
        }

        foreach (KeyValuePair<string, float> pair in entry.Joints)
        {
            string joint = pair.Key;
            float weight = pair.Value;
            int index = RequireJoint(joint, "mask " + mask);
            weights[index] = weight;
        }

        return weights;
    }

    private int RequireJoint(string name, string where)
    {
        int joint = Find(name);
        if (joint < 0)
        {
            throw new InvalidDataException("The skeleton's " + where + " name " + name + ", which isn't one of its joints.");
        }

        return joint;
    }
}
