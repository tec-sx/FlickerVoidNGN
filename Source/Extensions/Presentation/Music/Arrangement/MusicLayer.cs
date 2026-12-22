using System.Collections.Generic;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Arrangement;

/// <summary>
/// One row of an arrangement: clips of its sounds on the bars, and fills it plays when a cue it sounds in starts or ends; or, when it
/// <see cref="Scatters"/>, single sounds thrown around the listener while it is wanted, its clips then marking only where it does.
/// </summary>
public sealed class MusicLayer
{
    public string Name;
    public readonly List<MusicClip> Clips = new List<MusicClip>();
    public readonly List<MusicFill> Fills = new List<MusicFill>();

    /// <summary>The tempo its files were made at; when it differs from the arrangement's they are stretched to it without changing their pitch. 0 for the arrangement's own.</summary>
    public float Tempo;
    public float Gain = 1;

    /// <summary>The bus it is mixed on; none for the arrangement's own.</summary>
    public AudioBusType? Bus;

    /// <summary>Tags that bring the layer in while one of them, or a tag below one, is asked for; a layer with triggers sounds only then.</summary>
    public readonly List<Tag> Triggers = new List<Tag>();

    /// <summary>What must hold for the layer to sound, checked with the listener as instigator.</summary>
    public ConditionSet When = ConditionSet.Empty;

    /// <summary>The seconds it fades in over when it comes in within a cue (and, without a grid, on every change).</summary>
    public float FadeIn;

    /// <summary>The seconds it fades out over when it goes out within a cue (and, without a grid, on every change).</summary>
    public float FadeOut;

    public bool Scatters;

    /// <summary>The <c>.slsound</c> files a scatter layer throws, one at a time in <see cref="ScatterOrder"/>.</summary>
    public readonly List<string> ScatterSounds = new List<string>();
    public MusicScatterOrderType ScatterOrder;

    /// <summary>The seed of a scatter layer's order, waits and places, the same each time it comes in; 0 for new ones each time.</summary>
    public int ScatterSeed;

    /// <summary>The shortest and longest wait in seconds between two scattered sounds.</summary>
    public float EveryMin = 10;
    public float EveryMax = 30;

    /// <summary>The nearest and farthest a scattered sound is thrown from the listener, in metres.</summary>
    public float NearDistance = 5;
    public float FarDistance = 15;

    public MusicLayer(string name)
    {
        Name = name;
    }

    /// <summary>Whether it scatters and has sounds to throw.</summary>
    public bool IsScattering
    {
        get
        {
            return Scatters && ScatterSounds.Count > 0;
        }
    }

    /// <summary>Its fill of a kind for a cue, by the cue's name; -1 when it has none.</summary>
    public int FindFill(Tag cue, MusicFillKindType kind)
    {
        for (int i = 0; i < Fills.Count; i++)
        {
            MusicFill fill = Fills[i];
            if (fill.Kind == kind && fill.Cue == cue && fill.Sound.Length > 0)
            {
                return i;
            }
        }

        return -1;
    }
}
