using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>A situation the mix changes for, named by a tag: while it holds, its ducks lower and dull buses, fading in and out over <see cref="Fade"/> seconds.</summary>
public sealed class MixState
{
    public readonly Tag Name;
    public readonly MixDuck[] Ducks;
    public readonly float Fade;

    public MixState(Tag name, MixDuck[] ducks, float fade)
    {
        Name = name;
        Ducks = ducks;
        Fade = fade;
    }
}
