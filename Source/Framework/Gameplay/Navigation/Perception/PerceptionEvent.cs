using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Navigation.Perception;

/// <summary>Something was seen, lost from sight or heard: who perceived, whom (the noise's source for a noise), where, and its kind.</summary>
public readonly struct PerceptionEvent
{
    public readonly Entity Perceiver;
    public readonly Entity Target;
    public readonly Vector3 Point;
    public readonly Tag Kind;

    public PerceptionEvent(Entity perceiver, Entity target, Vector3 point, Tag kind)
    {
        Perceiver = perceiver;
        Target = target;
        Point = point;
        Kind = kind;
    }
}
