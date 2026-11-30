using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

using FlickerVoid.Engine.Audio.Mixing;
using FlickerVoid.Engine.Gameplay.Conditions;
using FlickerVoid.Engine.Gameplay.Tags;
using FlickerVoid.Engine.Runtime.Components;

namespace FlickerVoid.Engine.Audio.Music;

/// <summary>
/// One row of an arrangement: clips of its sounds on the bars, and fills it plays when a cue it sounds in starts or ends; or,
/// when it <see cref="Scatters"/>, single sounds thrown around the listener while it is wanted, in place of clips.
/// </summary>
public sealed class MusicLayer
{
    public string Name { get; set; } = string.Empty;

    /// <summary>The name of the icon the editor shows it with (a drum, a guitar, a dog); empty for the editor's own choice. The game does not read it.</summary>
    public string Icon { get; set; } = string.Empty;

    /// <summary>The group of sounds its clips are picked from (a tag under <c>Sound</c>); empty for none. The game does not need it to play.</summary>
    public Tag Group { get; set; }

    /// <summary>The group of sounds its fills are picked from, apart from its clips'; empty for none. The game does not need it to play.</summary>
    public Tag FillGroup { get; set; }

    public List<MusicClip> Clips { get; set; } = [];

    public List<MusicFill> Fills { get; set; } = [];

    /// <summary>The tempo its files were exported at; when it differs from the arrangement's they are stretched to it without changing their pitch. 0 for the arrangement's own.</summary>
    [Range(0, 400)]
    public float Tempo { get; set; }

    public float Gain { get; set; } = 1;

    /// <summary>The bus it is mixed on; none for the arrangement's own.</summary>
    public AudioBusType? Bus { get; set; }

    /// <summary>Tags that bring the layer in while a music area or a script asks for one of them, or for a tag below it; a layer with triggers sounds only then.</summary>
    public List<Tag> Triggers { get; set; } = [];

    /// <summary>What must hold for the layer to sound, checked for the listener; empty always holds.</summary>
    public ConditionSet When { get; set; } = new();

    /// <summary>The seconds it fades in over when it comes in within a cue (and, without a grid, on every change).</summary>
    [Range(0, 600)]
    public float FadeIn { get; set; }

    /// <summary>The seconds it fades out over when it goes out within a cue (and, without a grid, on every change).</summary>
    [Range(0, 600)]
    public float FadeOut { get; set; }

    /// <summary>Whether the layer throws single sounds around the listener while it is wanted, in place of clips.</summary>
    public bool Scatters { get; set; }

    /// <summary>The <c>sound</c> data assets a scatter layer throws, one at a time in <see cref="ScatterOrder"/>.</summary>
    [ContentFile(".fvsound", ".fvdata", DataType = "sound")]
    public List<string> ScatterSounds { get; set; } = [];

    public MusicScatterOrder ScatterOrder { get; set; }

    /// <summary>The seed of a scatter layer's random order, waits and places, the same each time it comes in; 0 for new ones each time.</summary>
    public int ScatterSeed { get; set; }

    /// <summary>The shortest wait in seconds between two scattered sounds.</summary>
    [Range(0, 3600)]
    public float EveryMin { get; set; } = 10;

    /// <summary>The longest wait in seconds between two scattered sounds.</summary>
    [Range(0, 3600)]
    public float EveryMax { get; set; } = 30;

    /// <summary>The nearest a scattered sound is thrown from the listener, in metres.</summary>
    public float NearDistance { get; set; } = 5;

    /// <summary>The farthest a scattered sound is thrown from the listener, in metres.</summary>
    public float FarDistance { get; set; } = 15;

    /// <summary>Whether it scatters and has sounds to throw.</summary>
    [JsonIgnore]
    public bool IsScattering => Scatters && ScatterSounds.Count > 0;

    /// <summary>Whether it plays only when asked, by a tag at or below one of its triggers.</summary>
    [JsonIgnore]
    public bool IsRequested => Triggers.Count > 0;

    /// <summary>Whether an ask for a tag brings this layer in.</summary>
    public bool IsAskedBy(Tag asked) => Triggers.Any(trigger => asked.MatchesTag(trigger));

    /// <summary>Its fill of a kind for a cue, by the cue's name; null when it has none.</summary>
    public MusicFill? FindFill(string cue, MusicFillKind kind)
    {
        foreach (MusicFill fill in Fills)
        {
            if (fill.Kind == kind && fill.Sound.Length > 0 && string.Equals(fill.Cue, cue, StringComparison.OrdinalIgnoreCase))
            {
                return fill;
            }
        }

        return null;
    }
}
