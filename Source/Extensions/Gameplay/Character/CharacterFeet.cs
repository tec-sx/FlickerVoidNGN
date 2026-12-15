using System.Text.Json;
using Straylight.Framework.Gameplay.Animation;

namespace Straylight.Extensions.Gameplay.Character;

/// <summary>Feet lock and ground alignment: the leg handles, and whether feet lock, align to the slope and lower the pelvis.</summary>
public sealed class CharacterFeet : IAnimationData
{
    /// <summary>The left leg's limb; empty turns the feet off.</summary>
    public string Left = "";

    public string Right = "";

    /// <summary>A four-legged character's left foreleg's limb; empty stands the character on its legs alone.</summary>
    public string FrontLeft = "";

    public string FrontRight = "";

    public bool Lock = true;

    public bool Align = true;

    public bool Pelvis = true;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Left = reader.ReadString(data, "left", Left);
        Right = reader.ReadString(data, "right", Right);
        FrontLeft = reader.ReadString(data, "frontLeft", FrontLeft);
        FrontRight = reader.ReadString(data, "frontRight", FrontRight);
        Lock = reader.ReadBool(data, "lock", Lock);
        Align = reader.ReadBool(data, "align", Align);
        Pelvis = reader.ReadBool(data, "pelvis", Pelvis);
    }
}
