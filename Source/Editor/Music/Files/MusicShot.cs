using Straylight.Engine.Managers.Sound;
using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Music.Files;

/// <summary>
/// A shot layer: one sound placed in blocks on the arrangement's grid. Triggered, it queues its next block after the playhead in the
/// cue heard, which plays when the music reaches it; a cue change drops it, and triggers while one is queued are ignored.
/// </summary>
public sealed class MusicShot
{
    public string Name { get; set; } = string.Empty;

    [ContentFile(".wav", ".ogg", ".slsound")]
    public string Sound { get; set; } = string.Empty;

    public List<MusicShotBlock> Blocks { get; set; } = [];

    public float Gain { get; set; } = 1;

    /// <summary>The bus it is mixed on; none for the arrangement's own.</summary>
    public AudioBusType? Bus { get; set; }

    /// <summary>Tags that trigger it when they start being asked for.</summary>
    public List<Tag> Triggers { get; set; } = [];
}
