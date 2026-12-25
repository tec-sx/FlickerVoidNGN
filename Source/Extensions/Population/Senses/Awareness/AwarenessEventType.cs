namespace Straylight.Extensions.Senses.Awareness;

/// <summary>What happened in a perceiver's mind.</summary>
public enum AwarenessEventType : byte
{
    Rose,
    Fell,

    /// <summary>One it was sure of has been out of its senses for its <see cref="SensesDescription.LoseSeconds"/>.</summary>
    Lost,

    Forgotten,

    /// <summary>Another told it, <see cref="AwarenessEvent.From"/>.</summary>
    Told,
}
