using Straylight.Framework;

namespace Straylight.Kits.Story;

/// <summary>The story kit's turn, late in the logic: evaluates the quests at the start and as facts change (its events are cleared by <see cref="StoryEventsSystem"/>).</summary>
public sealed class StorySystem : GameSystem
{
    public const int Order = 50;

    private readonly Quests _quests;
    private readonly Game _game;
    private long _seen;

    public StorySystem(Quests quests, Game game)
        : base("story kit")
    {
        _quests = quests;
        _game = game;
    }

    public override void Update(in FrameTime time)
    {
        long number = _game.RuleChanges.Number;
        if (number == _seen)
        {
            return;
        }

        _seen = number;
        _quests.Evaluate();
    }
}
