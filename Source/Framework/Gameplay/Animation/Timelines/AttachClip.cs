using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>Hangs a bound entity on a joint of the lane's character while it lasts, as a key held in a hand, and leaves it where it was at its end.</summary>
public sealed class AttachClip : TimelineClip
{
    /// <summary>The binding of what is hung.</summary>
    public string Item = "";

    /// <summary>The joint it hangs on.</summary>
    public string Socket = "";

    public Vector3 Offset;

    public Quaternion Rotation = Quaternion.Identity;

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Item = reader.ReadString(data, "item", Item);
        Socket = reader.ReadString(data, "socket", Socket);
        Offset = reader.ReadVector3(data, "offset", Offset);
        Rotation = reader.ReadQuaternion(data, "rotation", Rotation);
    }
}
