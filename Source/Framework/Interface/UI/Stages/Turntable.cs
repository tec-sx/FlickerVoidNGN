namespace Straylight.Framework.Interface.UI.Stages;

/// <summary>Turns its entity about the world's up axis while its stage is shown: by real seconds, and as the pointer drags across the stage.</summary>
public struct Turntable
{
    /// <summary>Degrees a second, paused or not.</summary>
    public float Speed;

    /// <summary>Degrees a unit of the layout the pointer is dragged to the right.</summary>
    public float DragSpeed;
}
