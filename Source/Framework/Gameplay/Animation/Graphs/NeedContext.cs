using System;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>
/// What a node sees while its graph is compiled, level of detail by level: the joints its own pose is needed at, which it passes
/// on to the pose inputs that give them. An input given nothing isn't needed at that level, and a sampler decodes only the
/// joints its pose is needed at.
/// </summary>
public sealed class NeedContext
{
    private readonly float[]?[] _needs;
    private readonly int[][] _sources;
    private readonly GraphPin[][] _pins;
    private readonly float[][] _defaults;
    private readonly object?[] _data;
    private int _node;

    internal NeedContext(int lod, float[]?[] needs, int[][] sources, GraphPin[][] pins, float[][] defaults, object?[] data)
    {
        Lod = lod;
        _needs = needs;
        _sources = sources;
        _pins = pins;
        _defaults = defaults;
        _data = data;
    }

    public readonly int Lod;

    /// <summary>1 for each joint the node's pose is needed at, 0 for the rest.</summary>
    public ReadOnlySpan<float> Output
    {
        get
        {
            return _needs[_node];
        }
    }

    public bool IsLinked(int pin)
    {
        return _sources[_node][pin] >= 0;
    }

    /// <summary>The value an unlinked value pin gives.</summary>
    public float Default(int pin)
    {
        return _defaults[_node][pin];
    }

    public T Data<T>()
    {
        return (T)_data[_node]!;
    }

    /// <summary>The input needs every joint the output is needed at.</summary>
    public void Pass(int pin)
    {
        float[]? input = Find(pin);
        if (input is null)
        {
            return;
        }

        ReadOnlySpan<float> output = Output;
        for (int joint = 0; joint < output.Length; joint++)
        {
            input[joint] = MathF.Max(input[joint], output[joint]);
        }
    }

    /// <summary>Every pose input needs every joint the output is needed at.</summary>
    public void PassAll()
    {
        GraphPin[] pins = _pins[_node];
        for (int pin = 0; pin < pins.Length; pin++)
        {
            if (pins[pin].Kind == PinKind.Pose)
            {
                Pass(pin);
            }
        }
    }

    /// <summary>The input needs the joints the output is needed at that the mask weighs above 0.</summary>
    public void PassInside(int pin, ReadOnlySpan<float> mask)
    {
        PassWhere(pin, mask, true);
    }

    /// <summary>The input needs the joints the output is needed at that the mask weighs below 1.</summary>
    public void PassOutside(int pin, ReadOnlySpan<float> mask)
    {
        PassWhere(pin, mask, false);
    }

    /// <summary>The input needs, for each joint the output is needed at, the joint the map gives, as a mirror reads its counterpart.</summary>
    public void PassMapped(int pin, ReadOnlySpan<int> joints)
    {
        float[]? input = Find(pin);
        if (input is null)
        {
            return;
        }

        ReadOnlySpan<float> output = Output;
        for (int joint = 0; joint < joints.Length; joint++)
        {
            int source = joints[joint];
            input[source] = MathF.Max(input[source], output[joint]);
        }
    }

    internal void Start(int node)
    {
        _node = node;
    }

    private void PassWhere(int pin, ReadOnlySpan<float> mask, bool inside)
    {
        float[]? input = Find(pin);
        if (input is null)
        {
            return;
        }

        ReadOnlySpan<float> output = Output;
        for (int joint = 0; joint < output.Length; joint++)
        {
            bool shown = inside ? mask[joint] > 0 : mask[joint] < 1;
            if (shown)
            {
                input[joint] = MathF.Max(input[joint], output[joint]);
            }
        }
    }

    private float[]? Find(int pin)
    {
        int source = _sources[_node][pin];
        if (source < 0)
        {
            return null;
        }

        return _needs[source];
    }
}
