using FlickerVoid.Engine.Animation.Playables;

namespace FlickerVoid.Engine.Animation.Graphs;

/// <summary>What one scope of a character plays: the playable now and its play, and while a cross-fade lasts the one before.</summary>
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
}
