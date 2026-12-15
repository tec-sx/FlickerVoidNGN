using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>How the character looks and aims: the turning limits, each joint's share of the turn, the eyes and optional look poses.</summary>
public sealed class CharacterLook : IAnimationData
{
    /// <summary>The most the look turns left or right, in degrees.</summary>
    public float Yaw = 80;

    /// <summary>The most the look turns up or down, in degrees.</summary>
    public float Pitch = 45;

    /// <summary>The joints that turn and each one's share of the turn.</summary>
    public Dictionary<string, float> Joints = new Dictionary<string, float>();

    /// <summary>The eye joints, which turn last; none when empty.</summary>
    public List<string> Eyes = new List<string>();

    /// <summary>A blend space of authored look poses used instead of turning joints; empty for none.</summary>
    public string Poses = "";

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Yaw = reader.ReadFloat(data, "yaw", Yaw);
        Pitch = reader.ReadFloat(data, "pitch", Pitch);
        Joints = reader.ReadFloatMap(data, "joints", Joints);
        Eyes = reader.ReadStringList(data, "eyes", Eyes);
        Poses = reader.ReadString(data, "poses", Poses);
    }
}
