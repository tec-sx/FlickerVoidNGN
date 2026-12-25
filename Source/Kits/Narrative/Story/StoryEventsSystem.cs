using Straylight.Framework;

namespace Straylight.Kits.Story;

/// <summary>Clears the story kit's events first in the frame, so its readers see each change of the frame once, whenever in the logic it came.</summary>
public sealed class StoryEventsSystem : GameSystem
{
    public const int Order = -1000;

    private readonly Quests _quests;

    public StoryEventsSystem(Quests quests)
        : base("story kit events")
    {
        _quests = quests;
    }

    public override void Update(in FrameTime time)
    {
        _quests.Events.Clear();
    }
}
