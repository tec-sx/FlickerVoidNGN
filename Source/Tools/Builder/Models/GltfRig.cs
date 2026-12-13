using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Compression;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

using SharpGLTF.Animations;
using SharpGLTF.Schema2;
using SharpGLTF.Transforms;

using GltfAnimation = SharpGLTF.Schema2.Animation;

namespace FlickerVoid.Tools.Builder.Models;

/// <summary>
/// A glTF skin's joints as a rig: each after its parent, keeping the skin's order where it already is, named uniquely without a
/// namespace (Mixamo's <c>mixamorig:</c>), with the
/// nearest joint above each as its parent; a joint with none is placed in the model by every node above it. Samples the model's
/// animations into raw clips of those joints at the rate their keys were made at, with the morph weights they key as curves
/// named after the morphs (<see cref="GltfMorphs"/>), all sized by <see cref="Scale"/>.
/// </summary>
internal sealed class GltfRig
{
    private const float DefaultFrameRate = 30;
    private const float MostFrameRate = 120;

    private readonly Node[] _nodes;

    public GltfRig(Skin skin)
    {
        Skin = skin;
        int count = skin.JointsCount;
        int[] skinParents = FindSkinParents(skin);
        Order = OrderParentsFirst(skinParents);
        Remap = new int[count];
        for (int joint = 0; joint < count; joint++)
        {
            Remap[Order[joint]] = joint;
        }

        _nodes = new Node[count];
        Names = new string[count];
        Parents = new int[count];
        HashSet<string> used = new(StringComparer.Ordinal);
        for (int joint = 0; joint < count; joint++)
        {
            int skinJoint = Order[joint];
            Node node = skin.Joints[skinJoint];
            _nodes[joint] = node;
            Names[joint] = NameUniquely(node.Name, joint, used);
            int parent = skinParents[skinJoint];
            Parents[joint] = parent < 0 ? -1 : Remap[parent];
        }
    }

    public Skin Skin { get; }

    /// <summary>The skin's joint each rig joint is.</summary>
    public int[] Order { get; }

    /// <summary>The rig joint each of the skin's joints became, which vertices' joint indices are mapped through.</summary>
    public int[] Remap { get; }

    public string[] Names { get; }

    public int[] Parents { get; }

    public int JointCount => _nodes.Length;

    /// <summary>How much larger the rig and its takes are made than the file has them: every joint's place, as a uniform scale of the whole model moves it.</summary>
    public float Scale { get; init; } = 1;

    /// <summary>The take an animation becomes is named after it, or after its place in the file when it has no name.</summary>
    public static string NameOf(GltfAnimation animation) => animation.Name ?? $"Take {animation.LogicalIndex}";

    /// <summary>
    /// The rig with its rest pose and inverse bind poses, the model's morphs, and its animations as takes compressed with
    /// <paramref name="options"/>.
    /// </summary>
    public Rig ToRig(IReadOnlyList<GltfAnimation> animations, ClipOptions options)
    {
        JointTransform[] rest = new JointTransform[JointCount];
        JointTransform[] inverseBinds = new JointTransform[JointCount];
        IReadOnlyList<Matrix4x4> skinInverseBinds = Skin.InverseBindMatrices;
        for (int joint = 0; joint < JointCount; joint++)
        {
            rest[joint] = GetLocal(joint, null, 0);
            Matrix4x4 inverseBind = Matrix4x4.Identity;
            if (Order[joint] < skinInverseBinds.Count)
            {
                inverseBind = skinInverseBinds[Order[joint]];
            }

            JointTransform bind = JointTransform.FromMatrix(inverseBind);
            inverseBinds[joint] = bind with { Translation = bind.Translation * Scale };
        }

        Clip[] takes = new Clip[animations.Count];
        for (int index = 0; index < takes.Length; index++)
        {
            RawClip raw = Sample(animations[index], rest);
            takes[index] = ClipCompressor.Compress(raw, options);
        }

        List<string> morphs = GltfMorphs.Collect(Skin.LogicalParent);
        return new Rig { Names = Names, Parents = Parents, Rest = rest, InverseBinds = inverseBinds, Morphs = [.. morphs], Takes = takes };
    }

    /// <summary>The animation sampled at the rate its keys were made at, every joint in its parent's space.</summary>
    public RawClip Sample(GltfAnimation animation, JointTransform[]? rest = null)
    {
        if (rest is null)
        {
            rest = new JointTransform[JointCount];
            for (int joint = 0; joint < JointCount; joint++)
            {
                rest[joint] = GetLocal(joint, null, 0);
            }
        }

        float frameRate = FindFrameRate(animation);
        float duration = animation.Duration;
        int frameCount = (int)MathF.Round(duration * frameRate) + 1;
        JointTransform[] frames = new JointTransform[frameCount * JointCount];
        for (int frame = 0; frame < frameCount; frame++)
        {
            float time = MathF.Min(frame / frameRate, duration);
            for (int joint = 0; joint < JointCount; joint++)
            {
                frames[(frame * JointCount) + joint] = GetLocal(joint, animation, time);
            }
        }

        string name = NameOf(animation);
        Dictionary<string, float[]> curves = SampleMorphs(animation, frameRate, frameCount);
        return new RawClip { Name = name, FrameRate = frameRate, FrameCount = frameCount, Joints = Names, Parents = Parents, Rest = rest, Frames = frames, Curves = curves };
    }

    /// <summary>
    /// The rate the animation's keys were made at: one over the shortest step between two of its keys, rounded to whole frames a
    /// second, at most 120; 30 for an animation of one key.
    /// </summary>
    public static float FindFrameRate(GltfAnimation animation)
    {
        List<float> times = [];
        foreach (AnimationChannel channel in animation.Channels)
        {
            switch (channel.TargetNodePath)
            {
                case PropertyPath.translation:
                    AddTimes(channel.GetTranslationSampler(), times);
                    break;
                case PropertyPath.rotation:
                    AddTimes(channel.GetRotationSampler(), times);
                    break;
                case PropertyPath.scale:
                    AddTimes(channel.GetScaleSampler(), times);
                    break;
                case PropertyPath.weights:
                    AddTimes(channel.GetMorphSampler(), times);
                    break;
            }
        }

        times.Sort();
        float shortest = float.MaxValue;
        for (int index = 1; index < times.Count; index++)
        {
            float step = times[index] - times[index - 1];
            if (step > 1e-4f)
            {
                shortest = MathF.Min(shortest, step);
            }
        }

        if (shortest == float.MaxValue)
        {
            return DefaultFrameRate;
        }

        float rate = MathF.Round(1 / shortest);
        return Math.Clamp(rate, 1, MostFrameRate);
    }

    // The weight of each morph the animation keys at every frame, named as the model names its mesh's targets.
    private static Dictionary<string, float[]> SampleMorphs(GltfAnimation animation, float frameRate, int frameCount)
    {
        Dictionary<string, float[]> curves = new(StringComparer.Ordinal);
        float duration = animation.Duration;
        foreach (AnimationChannel channel in animation.Channels)
        {
            if (channel.TargetNodePath != PropertyPath.weights || channel.TargetNode?.Mesh is not { } mesh)
            {
                continue;
            }

            string[] names = GltfMorphs.Name(mesh);
            IAnimationSampler<float[]> sampler = channel.GetMorphSampler();
            ICurveSampler<float[]> curve = sampler.CreateCurveSampler();
            for (int frame = 0; frame < frameCount; frame++)
            {
                float time = MathF.Min(frame / frameRate, duration);
                float[] weights = curve.GetPoint(time);
                int count = Math.Min(names.Length, weights.Length);
                for (int target = 0; target < count; target++)
                {
                    if (!curves.TryGetValue(names[target], out float[]? values))
                    {
                        values = new float[frameCount];
                        curves[names[target]] = values;
                    }

                    values[frame] = weights[target];
                }
            }
        }

        return curves;
    }

    private static void AddTimes<T>(IAnimationSampler<T>? sampler, List<float> times)
    {
        if (sampler is null)
        {
            return;
        }

        if (sampler.InterpolationMode == AnimationInterpolationMode.CUBICSPLINE)
        {
            foreach ((float key, _) in sampler.GetCubicKeys())
            {
                times.Add(key);
            }

            return;
        }

        foreach ((float key, _) in sampler.GetLinearKeys())
        {
            times.Add(key);
        }
    }

    // Each skin joint's nearest joint above it in the node tree, -1 for none.
    private static int[] FindSkinParents(Skin skin)
    {
        Dictionary<Node, int> indices = [];
        for (int joint = 0; joint < skin.JointsCount; joint++)
        {
            indices[skin.Joints[joint]] = joint;
        }

        int[] parents = new int[skin.JointsCount];
        for (int joint = 0; joint < parents.Length; joint++)
        {
            parents[joint] = -1;
            for (Node? above = skin.Joints[joint].VisualParent; above is not null; above = above.VisualParent)
            {
                if (indices.TryGetValue(above, out int parent))
                {
                    parents[joint] = parent;
                    break;
                }
            }
        }

        return parents;
    }

    // Joints in the skin's order, each held back until its parent is placed.
    private static int[] OrderParentsFirst(int[] parents)
    {
        int[] order = new int[parents.Length];
        bool[] placed = new bool[parents.Length];
        int count = 0;
        while (count < parents.Length)
        {
            int before = count;
            for (int joint = 0; joint < parents.Length; joint++)
            {
                if (!placed[joint] && (parents[joint] < 0 || placed[parents[joint]]))
                {
                    placed[joint] = true;
                    order[count] = joint;
                    count++;
                }
            }

            if (count == before)
            {
                throw new InvalidDataException("The skin's joints hang from each other in a loop.");
            }
        }

        return order;
    }

    // The joint's name without the namespace before its last colon (mixamorig:Hips is Hips), made unique by its index.
    private static string NameUniquely(string? name, int joint, HashSet<string> used)
    {
        string bare = name ?? "";
        int colon = bare.LastIndexOf(':');
        if (colon >= 0)
        {
            bare = bare[(colon + 1)..];
        }

        string unique = bare.Length == 0 ? $"joint{joint}" : bare;
        if (!used.Add(unique))
        {
            unique = $"{unique}_{joint}";
            used.Add(unique);
        }

        return unique;
    }

    private static JointTransform ToJoint(in AffineTransform transform)
    {
        if (transform.IsSRT)
        {
            return new JointTransform(transform.Rotation, transform.Translation, transform.Scale);
        }

        return JointTransform.FromMatrix(transform.Matrix);
    }

    // The joint in its parent's space at the time (the node's own transform when its parent joint is the node above it), or for
    // a joint without one, in the model's space; without an animation, at rest.
    /// <summary>The joint's place in its parent's at the time, sized by <see cref="Scale"/>.</summary>
    private JointTransform GetLocal(int joint, GltfAnimation? animation, float time)
    {
        JointTransform local = GetFileLocal(joint, animation, time);
        return local with { Translation = local.Translation * Scale };
    }

    private JointTransform GetFileLocal(int joint, GltfAnimation? animation, float time)
    {
        Node node = _nodes[joint];
        int parent = Parents[joint];
        if (parent >= 0 && ReferenceEquals(node.VisualParent, _nodes[parent]))
        {
            if (animation is null)
            {
                AffineTransform local = node.LocalTransform;
                return ToJoint(local);
            }

            AffineTransform animated = node.GetLocalTransform(animation, time);
            return ToJoint(animated);
        }

        Matrix4x4 world = GetWorld(node, animation, time);
        if (parent < 0)
        {
            return JointTransform.FromMatrix(world);
        }

        Matrix4x4 parentWorld = GetWorld(_nodes[parent], animation, time);
        Matrix4x4.Invert(parentWorld, out Matrix4x4 inverse);
        Matrix4x4 relative = world * inverse;
        return JointTransform.FromMatrix(relative);
    }

    private static Matrix4x4 GetWorld(Node node, GltfAnimation? animation, float time)
    {
        if (animation is null)
        {
            return node.WorldMatrix;
        }

        return node.GetWorldMatrix(animation, time);
    }
}
