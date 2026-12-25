using System;
using Straylight.Framework;
using Straylight.Kits.Attributes;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Abilities;

/// <summary>
/// The kit's turn, just before the attributes' clears its events, so what people were told since the last one is heard once: what
/// runs goes on, and the player's input is read. While the game is paused it only hears, as a rest taken in a menu gives uses back.
/// </summary>
public sealed class AbilitiesSystem : GameSystem
{
    public const int Order = AttributesSystem.Order - 50;

    private readonly Game _game;
    private readonly AbilityManager _abilities;
    private readonly Sheets _sheets;

    public AbilitiesSystem(Game game, AbilityManager abilities, Sheets sheets)
        : base("abilities")
    {
        _game = game;
        _abilities = abilities;
        _sheets = sheets;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        _abilities.Events.Clear();
        bool playing = !_game.Pauses.IsPaused;
        if (playing)
        {
            _abilities.StepRuns();
        }

        ReadOnlySpan<SheetEvent> told = _sheets.Events.AsSpan();
        _abilities.Hear(told);
        if (playing)
        {
            _abilities.ReadInput();
        }
    }
}
