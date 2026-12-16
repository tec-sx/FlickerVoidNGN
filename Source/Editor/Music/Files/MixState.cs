using System.Collections.Generic;

namespace Straylight.Editor.Music.Files;

/// <summary>A situation the mix changes for: while it holds, its ducks lower and dull buses, fading in and out over <see cref="Fade"/>.</summary>
public sealed class MixState
{
    public string Name { get; set; } = string.Empty;

    public List<MixDuck> Ducks { get; set; } = new List<MixDuck>();

    /// <summary>Seconds it takes to come in and to go out.</summary>
    public float Fade { get; set; } = 0.4f;
}
