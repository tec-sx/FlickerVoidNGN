namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>Reaches a limb of the character's rig for a place while it lasts, by its IK, turning its end too when it says so.</summary>
public sealed class ReachClip : TimelineClip
{
    /// <summary>The limb's name in the character file (<c>Arm.Right</c>).</summary>
    public string Limb { get; set; } = "";

    public TimelinePlace Target { get; set; } = new();

    /// <summary>Whether the limb's end turns to the place's rotation as well (into the face, for a <c>Reach</c>); it only moves otherwise.</summary>
    public bool Turn { get; set; }
}
