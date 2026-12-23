namespace Straylight.Extensions.Acts.Files;

/// <summary>What a version asks of where everybody stands before it is chosen.</summary>
public enum ActNeedType
{
    /// <summary>The role is no further than <see cref="ActNeed.To"/> metres from the other.</summary>
    Distance,

    /// <summary>The role stands on a side of the other: within <see cref="ActNeed.To"/> degrees of <see cref="ActNeed.From"/> from its front.</summary>
    Side,

    /// <summary>The role is taller than the other by <see cref="ActNeed.From"/> to <see cref="ActNeed.To"/> metres.</summary>
    Heights,

    /// <summary>Something solid stands within <see cref="ActNeed.To"/> metres behind the role's mark.</summary>
    Backed,

    /// <summary>Something that carries <see cref="ActNeed.Tag"/> is within <see cref="ActNeed.To"/> metres of the spot.</summary>
    Beside,
}
