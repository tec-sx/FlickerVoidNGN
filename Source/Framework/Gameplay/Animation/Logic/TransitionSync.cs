namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>Where the state a transition enters starts: from its start, or at the phase the state it leaves had reached.</summary>
public enum TransitionSync
{
    None,
    Phase,
}
