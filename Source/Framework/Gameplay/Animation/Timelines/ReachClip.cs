using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>Reaches a limb of the character's rig for a place while it lasts, by its IK, turning its end too when it says so.</summary>
public sealed class ReachClip : TimelineClip
{
    /// <summary>The limb's name in the character file (<c>Arm.Right</c>).</summary>
    public string Limb = "";

    public TimelinePlace Target = new TimelinePlace();

    /// <summary>Whether the limb's end turns to the place's rotation as well (into the face, for a <c>Reach</c>); it only moves otherwise.</summary>
    public bool Turn;

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Limb = reader.ReadString(data, "limb", Limb);
        Target = reader.ReadObject(data, "target", Target);
        Turn = reader.ReadBool(data, "turn", Turn);
    }
}
