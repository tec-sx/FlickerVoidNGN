using System.Collections.Generic;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Texts;
using Straylight.Framework.UI;
using Straylight.Framework.UI.Markers;
using Straylight.Framework.UI.Notes;
using Straylight.Framework.UI.Screens;
using Straylight.Framework.UI.Stages;
using Straylight.Kits.Interface;
using Straylight.Kits.Interface.Hud;
using Straylight.Samples.Courtyard.Interface.Hud;
using Straylight.Samples.Courtyard.Interface.World;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The kit's interface, where the game has one: the HUD's notes, which the Interface kit shows (the bell's ringing told for four
/// seconds), a keeper turning on a stage in a portrait at the top left, and a marker over the bell, kept on screen, placed again when a load
/// brings a new bell. What the board in the yard shows is given to it in the same way. Runs last in the frame, paused or not.
/// </summary>
public sealed class CourtyardInterface : GameSystem
{
    public const string StagePath = "Stages/Keeper.slscene";
    public const int StageLayer = 1;
    public const float NoteSeconds = 4;

    private static readonly EntityId BellId = new EntityId(1);
    private static readonly EntityId LanternId = new EntityId(8);
    private static readonly EntityId BoardId = new EntityId(0x21);
    private static readonly LocalizedText Ringing = new LocalizedText("Note.Bell", "The bell rings.", "Told as the bell in the yard rings.");
    private static readonly LocalizedText BellName = new LocalizedText("Marker.Bell", "Bell", "Over the bell in the yard.");
    private static readonly LocalizedText KeeperName = new LocalizedText("Portrait.Keeper", "A keeper", "Under the keeper turning in the portrait.");

    public readonly Stage Stage;

    /// <summary>What the board in the yard shows.</summary>
    public readonly BoardModel Board;

    private readonly Game _game;
    private readonly UIManager _ui;
    private MarkerHandle _bell;
    private int _noted;

    public CourtyardInterface(Game game, UIManager ui, InterfaceKit kit)
        : base("interface")
    {
        _game = game;
        _ui = ui;
        RunsWhilePaused = true;
        StageDescription description = new StageDescription(StageLayer);
        description.Mood = "Moods/Evening.slmood";
        Stage = ui.Stages.Create(StagePath, description);
        Board = new BoardModel(game.Lighting.Lights);
        kit.SetHudPart(HudPartType.TopLeft, new Portrait(KeeperName, Stage));
    }

    /// <summary>Where the bell's marker stands, as the interface was last laid out.</summary>
    public bool TryGetBellPlace(out MarkerPlace place)
    {
        return _ui.Markers.TryGetPlace(_bell, out place);
    }

    /// <summary>Tells the bell's ringing in the HUD's notes.</summary>
    public void Ring()
    {
        _ui.Notes.Post(in Ringing, null, NoteSeconds);
        Board.Rings++;
    }

    public override void Update(in FrameTime time)
    {
        IReadOnlyList<Note> notes = _ui.Notes.Notes;
        if (notes.Count > _noted)
        {
            Note newest = notes[notes.Count - 1];
            ReportSystem.Print(in time, "the HUD tells: " + newest.Text);
        }

        _noted = notes.Count;
        Board.Lantern = _game.Names.Find(LanternId);
        WorldScreen? board = _ui.Screens.Get(_game.Names.Find(BoardId));
        if (board != null)
        {
            board.Model = Board;
        }

        if (_ui.Markers.Contains(_bell))
        {
            return;
        }

        Entity bell = _game.Names.Find(BellId);
        if (bell.IsNone)
        {
            return;
        }

        _bell = _ui.Markers.Add(bell, 1.4f, new BellMarker(BellName));
        _ui.Markers.SetKeptOnScreen(_bell, true);
    }
}
