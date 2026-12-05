namespace FlickerVoid.Engine.Animation.Timelines;

/// <summary>Reaches a limb of the character's rig for a place while it lasts, by its IK.</summary>
public sealed class ReachClip : TimelineClip
{
    /// <summary>The limb's name in the character file (<c>Arm.Right</c>).</summary>
    public string Limb { get; set; } = "";

    public TimelinePlace Target { get; set; } = new();
}
