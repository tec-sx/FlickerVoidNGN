using System.Numerics;

namespace FlickerVoid.Engine.Animation.Timelines;

/// <summary>Hangs a bound entity on a joint of the lane's character while it lasts, as a key held in a hand, and leaves it where it was at its end.</summary>
public sealed class AttachClip : TimelineClip
{
    /// <summary>The binding of what is hung.</summary>
    public string Item { get; set; } = "";

    /// <summary>The joint or socket it hangs on.</summary>
    public string Socket { get; set; } = "";

    public Vector3 Offset { get; set; }

    public Quaternion Rotation { get; set; } = Quaternion.Identity;
}
