using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>Has the character look at a place while it lasts, over whatever the game gives it to look at.</summary>
public sealed class LookClip : TimelineClip
{
    public TimelinePlace Target = new TimelinePlace();

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Target = reader.ReadObject(data, "target", Target);
    }
}
