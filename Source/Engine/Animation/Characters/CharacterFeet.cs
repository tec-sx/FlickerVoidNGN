namespace FlickerVoid.Engine.Animation.Characters;

/// <summary>Feet lock and ground alignment: the leg handles, and whether feet lock, align to the slope and lower the pelvis.</summary>
public sealed class CharacterFeet
{
    /// <summary>The left leg's limb; empty turns the feet off.</summary>
    public string Left { get; set; } = "";

    public string Right { get; set; } = "";

    public bool Lock { get; set; } = true;

    public bool Align { get; set; } = true;

    public bool Pelvis { get; set; } = true;
}
