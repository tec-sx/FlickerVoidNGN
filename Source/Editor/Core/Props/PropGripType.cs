namespace Straylight.Editor.Core.Props;

/// <summary>What of the part or the light chosen is taken hold of in the view.</summary>
public enum PropGripType
{
    None,

    /// <summary>A side, drawn out or in.</summary>
    Side,

    /// <summary>The edge a door hangs by.</summary>
    Hinge,

    /// <summary>How far a door or a drawer opens.</summary>
    Opening,

    /// <summary>How far a light reaches.</summary>
    Reach,
}
