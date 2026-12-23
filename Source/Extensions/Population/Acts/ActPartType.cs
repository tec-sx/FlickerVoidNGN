namespace Straylight.Extensions.Acts;

/// <summary>Where somebody who takes part in an act is.</summary>
internal enum ActPartType
{
    /// <summary>Nobody is there for the role.</summary>
    None,

    /// <summary>To be sent to their mark.</summary>
    Asked,

    Walking,

    /// <summary>On the last step to their mark, or turning on it.</summary>
    Stepping,

    /// <summary>On their mark.</summary>
    There,
}
