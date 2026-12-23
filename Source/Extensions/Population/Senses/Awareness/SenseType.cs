namespace Straylight.Extensions.Senses.Awareness;

/// <summary>What told a perceiver of a subject.</summary>
public enum SenseType : byte
{
    Sight,
    Hearing,
    Smell,
    Touch,

    /// <summary>Somebody who knew.</summary>
    Told,
}
