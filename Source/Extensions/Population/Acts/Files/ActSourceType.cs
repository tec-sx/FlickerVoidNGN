namespace Straylight.Extensions.Acts.Files;

/// <summary>Where a role's person or thing comes from as an act starts.</summary>
public enum ActSourceType
{
    /// <summary>Whoever starts it.</summary>
    Instigator,

    /// <summary>Whom it is started with.</summary>
    Target,

    /// <summary>The one its caller gives by the role's name.</summary>
    Given,

    /// <summary>The nearest one around who carries the role's tag and is in no act.</summary>
    Found,
}
