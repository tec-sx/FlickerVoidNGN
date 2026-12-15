using Straylight.Framework.Gameplay.Animation.Playables;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>
/// What one scope of a character plays: the playable now and its play, and while a cross-fade lasts the one before or the pose it
/// fades from.
/// </summary>
internal struct ScopeState
{
    public Playable? Current;

    public SamplerState CurrentState;

    public Playable? Previous;

    public SamplerState PreviousState;

    /// <summary>The seconds the cross-fade takes.</summary>
    public float Fade;

    /// <summary>The seconds of the cross-fade gone.</summary>
    public float Faded;

    public FadeCurve Curve;

    /// <summary>
    /// Whether the cross-fade is from the scope's held pose (<see cref="PoseGraphInstance"/> keeps it) rather than from
    /// <see cref="Previous"/>: the pose shown when what played changed during a fade, or the rest pose when nothing played.
    /// </summary>
    public bool FromHeld;
}
