using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>A perceiver came to another stage with a subject, lost it, forgot it or was told of it, in the last pass of the senses.</summary>
public struct AwarenessEvent
{
    public Entity Perceiver;

    /// <summary>None for a noise nobody is known to have made.</summary>
    public Entity Subject;

    /// <summary>Who told it, when it was told.</summary>
    public Entity From;

    /// <summary>The subject's kind, or the noise's.</summary>
    public Tag Kind;
    public Vector3 Point;
    public AwarenessEventType Type;

    /// <summary>The stage it is at now.</summary>
    public AwarenessType Stage;
    public SenseType Sense;

    /// <summary>It is sure of one it has no memory of: a stranger until now.</summary>
    public bool IsFirst;
}
