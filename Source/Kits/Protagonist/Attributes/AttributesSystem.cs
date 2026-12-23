using System;
using Straylight.Framework;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;

namespace Straylight.Kits.Attributes;

/// <summary>
/// The kit's turn, early in the logic: clears its events, tells the kept people of a journey to another scene, ends what the world's
/// clock ended, and asks again what sleeps when anything conditions read moved. It runs while the game is paused too, so a coat put
/// on in a menu counts there; the clock stands then.
/// </summary>
public sealed class AttributesSystem : GameSystem
{
    /// <summary>After the inventory's turn; whoever reads each event once in the logic runs just before this.</summary>
    public const int Order = -900;

    private readonly Game _game;
    private readonly Sheets _sheets;
    private readonly Checks _checks;
    private readonly Tag _leftScene;
    private long _seen;

    public AttributesSystem(Game game, Sheets sheets, Checks checks, Tag leftScene)
        : base("attributes")
    {
        _game = game;
        _sheets = sheets;
        _checks = checks;
        _leftScene = leftScene;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        _sheets.Events.Clear();
        _checks.Events.Clear();
        ReadOnlySpan<SceneEvent> scenes = _game.Scenes.Events;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].Type == SceneEventType.Travelled)
            {
                _sheets.TellKept(_leftScene);
            }
        }

        long number = _game.RuleChanges.Number;
        bool moved = number != _seen;
        _seen = number;
        _sheets.Update(moved);
    }
}
