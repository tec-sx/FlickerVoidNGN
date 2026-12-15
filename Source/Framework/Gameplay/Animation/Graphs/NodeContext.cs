using System;
using System.Collections.Generic;
using Straylight.Framework.Gameplay.Animation.Playables;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>
/// What a node sees while a character runs it: its inputs' values and poses, its output, its memory and compiled data, and the
/// character's frame, level of detail and tags. Inputs are by pin index, in the order of the node's pins.
/// </summary>
public readonly struct NodeContext
{
    private readonly PoseGraphInstance _instance;
    private readonly int _node;

    internal NodeContext(PoseGraphInstance instance, int node, int part)
    {
        _instance = instance;
        _node = node;
        Part = part;
    }

    public Body Body
    {
        get
        {
            return _instance.Graph.Body;
        }
    }

    /// <summary>The seconds of this frame's update.</summary>
    public float DeltaTime
    {
        get
        {
            return _instance.DeltaTime;
        }
    }

    /// <summary>How many cuts the character's play has had; motion a node carries from frame to frame starts again when it changes.</summary>
    public int Cuts
    {
        get
        {
            return _instance.Cuts;
        }
    }

    /// <summary>The level of detail of this frame.</summary>
    public int Lod
    {
        get
        {
            return _instance.FrameLod;
        }
    }

    /// <summary>Whether the character was on screen when the game last drew it.</summary>
    public bool OnScreen
    {
        get
        {
            return _instance.OnScreen;
        }
    }

    /// <summary>The buffer the node writes its pose into; it may be the buffer of an input read for the last time here.</summary>
    public PoseBuffer Output
    {
        get
        {
            return _instance.GetOutput(_node);
        }
    }

    /// <summary>A pose buffer the node may use while it runs, kept by nothing else.</summary>
    public PoseBuffer Scratch
    {
        get
        {
            return _instance.Scratch;
        }
    }

    /// <summary>1 for each joint the node's pose is needed at, 0 for the rest; empty when every joint is.</summary>
    public ReadOnlySpan<float> Need
    {
        get
        {
            return _instance.Graph.GetNeed(_instance.FrameLod, _node);
        }
    }

    /// <summary>The node's own floats, kept by the character from frame to frame.</summary>
    public Span<float> Memory
    {
        get
        {
            return _instance.GetMemory(_node);
        }
    }

    /// <summary>The character's procedural set-up on the body; null when it has none, and the procedural nodes pass their pose on.</summary>
    public CharacterRig? Rig
    {
        get
        {
            return _instance.Rig;
        }
    }

    /// <summary>What the character's procedural nodes read from the world this frame.</summary>
    public ProceduralInputs Inputs
    {
        get
        {
            return _instance.Inputs;
        }
    }

    /// <summary>The pose seen in the skeleton's space, shared by the character's procedural nodes one at a time.</summary>
    public ModelPose Model
    {
        get
        {
            return _instance.Model;
        }
    }

    /// <summary>How this update moves the character; a node's update may replace it, as a warp does.</summary>
    public JointTransform RootMotion
    {
        get
        {
            return _instance.RootMotion;
        }

        set
        {
            _instance.SetRootMotion(value);
        }
    }

    /// <summary>The warp windows open in this frame's update: the scopes' found before any node's update, the graph's clip nodes' as they update.</summary>
    public IReadOnlyList<OpenWarp> Warps
    {
        get
        {
            return _instance.Warps;
        }
    }

    /// <summary>For a node run once per pose input, the input it runs after; otherwise -1.</summary>
    internal readonly int Part;

    internal PoseGraphInstance Instance => _instance;

    /// <summary>The data the node's <see cref="GraphNode.Compile"/> gave.</summary>
    public T Data<T>()
    {
        return (T)_instance.Graph.GetData(_node)!;
    }

    public bool IsLinked(int pin)
    {
        return _instance.Graph.GetSource(_node, pin) >= 0;
    }

    /// <summary>The value at a value pin: its link's, or the pin's own while unlinked.</summary>
    public float Value(int pin)
    {
        return _instance.GetPinValue(_node, pin);
    }

    /// <summary>The pose at a pose pin the node read this frame; an unlinked pin gives the rest pose, which is never written.</summary>
    public PoseBuffer Pose(int pin)
    {
        return _instance.GetPinPose(_node, pin);
    }

    /// <summary>Whether the node read the pose pin in this frame's update.</summary>
    public bool IsRead(int pin)
    {
        return _instance.IsRead(_node, pin);
    }

    /// <summary>Reads the pose pin this frame, so the nodes before it run.</summary>
    public void Read(int pin)
    {
        _instance.Read(_node, pin);
    }

    /// <summary>Reads every pose pin this frame.</summary>
    public void ReadAll()
    {
        _instance.ReadAll(_node);
    }

    /// <summary>The phase of what plays in the scope of that index (<see cref="GraphCompileContext.FindScope"/>): a share of a cycle, or a clip's.</summary>
    public float ScopePhase(int scope)
    {
        return _instance.GetPhase(scope);
    }

    /// <summary>Whether the character holds the tag or one below it.</summary>
    public bool HasTag(Tag tag)
    {
        return _instance.HasTag(tag);
    }

    /// <summary>The value of the parameter in the slot <see cref="GraphCompileContext.AddParameter"/> gave.</summary>
    public float Parameter(int slot)
    {
        return _instance.GetParameter(slot);
    }

    /// <summary>The node's own object for this character, made by <paramref name="create"/> the first time.</summary>
    public T State<T>()
        where T : class, new()
    {
        return _instance.GetState<T>(_node);
    }

    /// <summary>Writes the pose at the pin into the output, unless the output is already its buffer.</summary>
    public void CopyToOutput(int pin)
    {
        PoseBuffer input = Pose(pin);
        PoseBuffer output = Output;
        if (!ReferenceEquals(input, output))
        {
            output.CopyFrom(input);
        }
    }
}
