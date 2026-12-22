using Straylight.Extensions.Gameplay.Character.Stances;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Editor.Core.Setups.Timelines;

/// <summary>A timeline's stance, where its player stands before it plays: the Character extension's block of the timeline file.</summary>
public static class TimelineStances
{
    /// <summary>The place a stance stands its player at, beside the places a reach names.</summary>
    public const string Stand = "Stand";

    public static TimelineStance? Get(TimelineFile? file)
    {
        if (file is null)
        {
            return null;
        }

        TimelineBlock? block;
        if (!file.Blocks.TryGetValue(TimelineStance.Name, out block))
        {
            return null;
        }

        return block as TimelineStance;
    }

    /// <summary>Gives the timeline the stance, or takes its stance away for none.</summary>
    public static void Set(TimelineFile file, TimelineStance? stance)
    {
        if (stance is null)
        {
            file.Blocks.Remove(TimelineStance.Name);
            return;
        }

        file.Blocks[TimelineStance.Name] = stance;
    }
}
