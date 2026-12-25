namespace Straylight.Extensions.Vehicles.Towing;

/// <summary>Whether a driver could hang a trailer on or let theirs go now, and what keeps them from it.</summary>
public enum HitchStateType : byte
{
    /// <summary>It tows nothing and no trailer is near.</summary>
    NoTrailer,

    /// <summary>A trailer hangs on it and can be let go.</summary>
    Hitched,

    /// <summary>A trailer is within reach and can be hung on.</summary>
    Ready,

    /// <summary>It goes too fast for either.</summary>
    TooFast,

    /// <summary>The trailer's drawbar does not reach its ball.</summary>
    TooFar,

    /// <summary>The trailer hangs on another.</summary>
    Taken,

    /// <summary>The trailer lies on its side.</summary>
    Overturned,

    /// <summary>It has no ball to hang a trailer on, as a motorcycle has none.</summary>
    NoBall,
}
