using System;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>A weight from 0 to 1 for every joint of a skeleton, picking part of the body for a blend; padded with zeros to a pose's stride.</summary>
public sealed class JointMask
{
    private readonly float[] _weights;

    public JointMask(string name, float[] weights)
    {
        Name = name;
        _weights = weights;
    }

    public readonly string Name;

    public ReadOnlySpan<float> Weights => _weights;

    public float this[int joint]
    {
        get
        {
            return _weights[joint];
        }
    }
}
