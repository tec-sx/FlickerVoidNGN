using Straylight.Framework;

namespace Straylight.Kits.Story;

/// <summary>The story kit's turn, late in the logic: clears last frame's events, and evaluates the quests at the start and as facts change.</summary>
public sealed class StorySystem : GameSystem
{
    public const int Order = 50;

    private readonly Quests _quests;
    private readonly Game _game;
    private bool _started;

    public StorySystem(Quests quests, Game game)
        : base("story kit")
    {
        _quests = quests;
        _game = game;
    }

    public override void Update(in FrameTime time)
    {
        _quests.Events.Clear();
        if (_started && _game.Facts.Changes.Length == 0)
        {
            return;
        }

        _started = true;
        _quests.Evaluate();
    }
}
