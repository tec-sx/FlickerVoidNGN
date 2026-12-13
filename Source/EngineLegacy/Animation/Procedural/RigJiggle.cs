using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>A jiggle chain found on a skeleton: its joints, parents first, its settings and the proxies it collides with.</summary>
public sealed record RigJiggle(string Name, int[] Joints, CharacterJiggle Settings, RigProxy[] Proxies);
