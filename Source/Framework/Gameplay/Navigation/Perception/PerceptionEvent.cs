using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Navigation.Perception;

/// <summary>Something was seen, lost from sight or heard: who perceived, whom (the noise's source for a noise), where, and its kind.</summary>
public readonly struct PerceptionEvent
{
    public readonly Entity Perceiver;
    public readonly Entity Target;
    public readonly Vector3 Point;
    public readonly Tag Kind;

    /// <summary>A heard noise's loudness; 0 for what was seen and lost.</summary>
    public readonly float Loudness;

    public PerceptionEvent(Entity perceiver, Entity target, Vector3 point, Tag kind, float loudness = 0)
    {
        Perceiver = perceiver;
        Target = target;
        Point = point;
        Kind = kind;
        Loudness = loudness;
    }
}
