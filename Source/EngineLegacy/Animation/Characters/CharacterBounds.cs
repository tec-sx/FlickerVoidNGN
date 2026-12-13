using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>The joints the character's bounds include and how far they reach past them, so a waving arm does not get it culled.</summary>
public sealed class CharacterBounds
{
    public List<string> Include { get; set; } = [];

    /// <summary>How far the bounds reach past the included joints, in metres along each axis.</summary>
    public Vector3 Extend { get; set; }
}
