using Straylight.Framework.Gameplay.Animation.Characters;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>A jiggle chain found on a skeleton: its joints, parents first, its settings and the proxies it collides with.</summary>
public sealed class RigJiggle
{
    public readonly string Name;

    public readonly int[] Joints;

    public readonly CharacterJiggle Settings;

    public readonly RigProxy[] Proxies;

    public RigJiggle(string name, int[] joints, CharacterJiggle settings, RigProxy[] proxies)
    {
        Name = name;
        Joints = joints;
        Settings = settings;
        Proxies = proxies;
    }
}
