using FlickerVoid.Engine.Audio.Mixing;
using FlickerVoid.Engine.Gameplay.Tags;
using FlickerVoid.Engine.Runtime.Components;

namespace FlickerVoid.Engine.Audio.Music;

/// <summary>A named single sound an arrangement fires on its grid when gameplay asks for it, such as a chord when a key is found; fired again while it plays, it starts over.</summary>
public sealed class MusicShot
{
    public string Name { get; set; } = string.Empty;

    [ContentFile(".wav", ".ogg", ".fvsound")]
    public string Sound { get; set; } = string.Empty;

    /// <summary>The line of the grid it waits for; <see cref="MusicQuantize.None"/> for at once.</summary>
    public MusicQuantize Snap { get; set; } = MusicQuantize.Beat;

    public float Gain { get; set; } = 1;

    /// <summary>The bus it is mixed on; none for the arrangement's own.</summary>
    public AudioBusType? Bus { get; set; }

    /// <summary>Tags that fire it when they start being asked for.</summary>
    public List<Tag> Triggers { get; set; } = [];
}
