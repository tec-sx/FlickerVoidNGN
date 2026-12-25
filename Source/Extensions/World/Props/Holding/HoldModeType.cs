namespace Straylight.Extensions.Props.Holding;

/// <summary>How a prop is held.</summary>
public enum HoldModeType : byte
{
    /// <summary>Lifted, turned as asked, passing by what is loose.</summary>
    Carry,

    /// <summary>Pulled along the ground by its grip, its weight on the ground.</summary>
    Drag,
}
