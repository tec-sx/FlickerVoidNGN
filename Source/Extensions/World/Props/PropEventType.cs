namespace Straylight.Extensions.Props;

/// <summary>What happens to props.</summary>
public enum PropEventType : byte
{
    Broke,
    Mended,

    /// <summary>A part that moves came to its open or its shut end.</summary>
    Opened,
    Closed,
    SwitchedOn,
    SwitchedOff,

    /// <summary>A knock turned a still one loose.</summary>
    Loosened,
    Ignited,
    BurntOut,
    Extinguished,
    Held,
    Dropped,
    Thrown,

    /// <summary>What was thrown met something.</summary>
    Landed,

    /// <summary>It came into the water.</summary>
    FellIn,

    /// <summary>Somebody sat down on a seat of it, or got up; the part is the seat's number among the file's helpers.</summary>
    Sat,
    Stood,
}
