using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>The joints the character's bounds include and how far they reach past them, so a waving arm does not get it culled.</summary>
public sealed class CharacterBounds : IAnimationData
{
    public List<string> Include = new List<string>();

    /// <summary>How far the bounds reach past the included joints, in metres along each axis.</summary>
    public Vector3 Extend;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Include = reader.ReadStringList(data, "include", Include);
        Extend = reader.ReadVector3(data, "extend", Extend);
    }
}
