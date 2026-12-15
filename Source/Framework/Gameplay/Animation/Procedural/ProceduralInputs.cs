using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>
/// What one character's procedural nodes read from the world each frame, in its skeleton's space: its place, how it moves, the
/// targets the game and its timelines name, the impulses started, and what it keeps of each trait, such as the ground under its
/// feet and where they were last posed.
/// </summary>
public sealed class ProceduralInputs
{
    private readonly Dictionary<string, RigTarget> _targets = new Dictionary<string, RigTarget>(StringComparer.Ordinal);
    private JointTransform _place = JointTransform.Identity;
    private JointTransform _back = JointTransform.Identity;
    private object?[] _traits = Array.Empty<object?>();

    /// <summary>Where the skeleton's space sits in the world: the character's position, rotation and scale.</summary>
    public JointTransform Place
    {
        get => _place;
        set
        {
            _place = value;
            _back = value.Inverse();
        }
    }

    /// <summary>How many of the skeleton's units make a metre of the world, by the place's height scale.</summary>
    public float UnitsPerMetre
    {
        get
        {
            float scale = MathF.Abs(_place.Scale.Y);
            if (scale < 1e-6f)
            {
                return 1;
            }

            return 1 / scale;
        }
    }

    /// <summary>How fast the character moves, in its skeleton's space and units a second.</summary>
    public Vector3 Velocity;

    /// <summary>How fast the character turns about its up axis, in radians a second, positive to its left.</summary>
    public float TurnRate;

    public IReadOnlyDictionary<string, RigTarget> Targets => _targets;

    public readonly List<StartedImpulse> Impulses = new List<StartedImpulse>();

    /// <summary>What the character keeps of the trait at the slot, which the trait prepares and its nodes read; null for nothing.</summary>
    public object? GetTrait(int slot)
    {
        if ((uint)slot < (uint)_traits.Length)
        {
            return _traits[slot];
        }

        return null;
    }

    public void SetTrait(int slot, object? state)
    {
        if (slot >= _traits.Length)
        {
            Array.Resize(ref _traits, slot + 1);
        }

        _traits[slot] = state;
    }

    public void SetTarget(string name, in RigTarget target)
    {
        _targets[name] = target;
    }

    public void ClearTargets()
    {
        _targets.Clear();
    }

    public bool TryGetTarget(string name, out RigTarget target)
    {
        return _targets.TryGetValue(name, out target);
    }

    /// <summary>A point of the world in the skeleton's space.</summary>
    public Vector3 ToSkeleton(Vector3 world)
    {
        return _back.TransformPoint(world);
    }

    /// <summary>A point of the skeleton's space in the world.</summary>
    public Vector3 ToWorld(Vector3 point)
    {
        return _place.TransformPoint(point);
    }

    /// <summary>A rotation of the world in the skeleton's space.</summary>
    public Quaternion ToSkeleton(Quaternion world)
    {
        return Quaternion.Normalize(_back.Rotation * world);
    }

    /// <summary>A direction of the world in the skeleton's space, its length kept.</summary>
    public Vector3 DirectionToSkeleton(Vector3 world)
    {
        return Vector3.Transform(world, _back.Rotation);
    }
}
