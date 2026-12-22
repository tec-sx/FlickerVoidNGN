using System;
using System.Collections.Generic;
using System.IO;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>
/// What a node sees while its graph is compiled for a body: the body, the assets, the skeleton's masks, the graph's scopes, and
/// the parameters and stored poses the graph's actors keep.
/// </summary>
public sealed class GraphCompileContext
{
    private readonly IAnimationAssets _assets;
    private readonly IReadOnlyList<string> _scopes;
    private readonly Dictionary<string, ClipBinding> _bindings = new Dictionary<string, ClipBinding>(StringComparer.Ordinal);
    private readonly Dictionary<string, BlendSpaceBinding> _blendSpaces = new Dictionary<string, BlendSpaceBinding>(StringComparer.Ordinal);
    private readonly List<string> _parameters = new List<string>();
    private readonly List<float> _parameterValues = new List<float>();
    private readonly List<string> _storedPoses = new List<string>();
    private PoseMirror? _mirror;

    internal GraphCompileContext(Body body, IAnimationAssets assets, IReadOnlyList<string> scopes)
    {
        Body = body;
        _assets = assets;
        _scopes = scopes;
    }

    public readonly Body Body;

    public Skeleton Skeleton
    {
        get
        {
            return Body.Skeleton;
        }
    }

    /// <summary>The mirror of the body's skeleton, made once for the graph.</summary>
    public PoseMirror Mirror
    {
        get
        {
            if (_mirror is null)
            {
                _mirror = new PoseMirror(Skeleton);
            }

            return _mirror;
        }
    }

    internal string NodeId = "";

    internal List<string> Parameters => _parameters;

    internal List<float> ParameterValues => _parameterValues;

    internal List<string> StoredPoses => _storedPoses;

    /// <summary>Whether a clip bound so far scales a joint.</summary>
    internal bool ScalesJoints { get; private set; }

    /// <summary>The clip at the path bound to the body, shared by every node playing it.</summary>
    public ClipBinding BindClip(string path)
    {
        ClipBinding? binding;
        if (_bindings.TryGetValue(path, out binding))
        {
            return binding;
        }

        Clip clip = _assets.FindClip(path) ?? throw Error("plays " + path + ", which can't be found.");
        binding = new ClipBinding(clip, Body);
        _bindings.Add(path, binding);
        ScalesJoints |= clip.ScalesJoints();
        return binding;
    }

    /// <summary>The blend space at the path bound to the body, shared by every node playing it.</summary>
    public BlendSpaceBinding BindBlendSpace(string path)
    {
        BlendSpaceBinding? binding;
        if (_blendSpaces.TryGetValue(path, out binding))
        {
            return binding;
        }

        BlendSpace space = _assets.FindBlendSpace(path) ?? throw Error("plays " + path + ", which can't be found.");
        binding = new BlendSpaceBinding(space, Body);
        _blendSpaces.Add(path, binding);
        ScalesJoints |= space.ScalesJoints();
        return binding;
    }

    /// <summary>The weights of the skeleton's mask of that name, padded to a pose's stride.</summary>
    public float[] FindMask(string name)
    {
        JointMask mask = Skeleton.FindMask(name) ?? throw Error("names the mask " + name + ", which the skeleton hasn't.");
        return mask.Weights.ToArray();
    }

    /// <summary>The skeleton's mask of that name as whole joints: 1 for each joint it weighs above 0, 0 for the rest.</summary>
    public float[] FindMaskJoints(string name)
    {
        float[] weights = FindMask(name);
        for (int joint = 0; joint < weights.Length; joint++)
        {
            weights[joint] = weights[joint] > 0 ? 1 : 0;
        }

        return weights;
    }

    /// <summary>The index of the graph's scope of that name.</summary>
    public int FindScope(string name)
    {
        for (int scope = 0; scope < _scopes.Count; scope++)
        {
            if (_scopes[scope] == name)
            {
                return scope;
            }
        }

        throw Error("names the scope " + name + ", which the graph doesn't list.");
    }

    /// <summary>The slot of the parameter of that name, added with <paramref name="initial"/> as its first value when new.</summary>
    public int AddParameter(string name, float initial)
    {
        int slot = _parameters.IndexOf(name);
        if (slot >= 0)
        {
            return slot;
        }

        _parameters.Add(name);
        _parameterValues.Add(initial);
        return _parameters.Count - 1;
    }

    /// <summary>The slot of the stored pose of that name, added when new.</summary>
    public int AddStoredPose(string name)
    {
        int slot = _storedPoses.IndexOf(name);
        if (slot >= 0)
        {
            return slot;
        }

        _storedPoses.Add(name);
        return _storedPoses.Count - 1;
    }

    /// <summary>An error about the node being compiled, its message going on from the node's name.</summary>
    public InvalidDataException Error(string message)
    {
        return new InvalidDataException("The pose graph's node " + NodeId + " " + message);
    }
}
