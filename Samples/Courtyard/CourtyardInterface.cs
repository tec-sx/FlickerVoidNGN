using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Interface.UI.Hud;
using Straylight.Framework.Interface.UI.Markers;
using Straylight.Framework.Interface.UI.Stages;
using Straylight.Framework.Interface.UI.Views;
using Straylight.Framework.Texts;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The kit's interface, where the game has one: the HUD's notes at the bottom left (the bell's ringing told for four seconds), a
/// keeper turning on a stage in a portrait at the top right, and a marker over the bell, kept on screen, placed again when a load
/// brings a new bell. Runs last in the frame, paused or not.
/// </summary>
public sealed class CourtyardInterface : GameSystem
{
    public const string StagePath = "Stages/Keeper.slscene";
    public const int StageLayer = 1;
    public const float NoteSeconds = 4;

    private static readonly EntityId BellId = new EntityId(1);
    private static readonly LocalizedText Ringing = new LocalizedText("Note.Bell", "The bell rings.", "Told as the bell in the yard rings.");
    private static readonly LocalizedText BellName = new LocalizedText("Marker.Bell", "Bell", "Over the bell in the yard.");
    private static readonly LocalizedText KeeperName = new LocalizedText("Portrait.Keeper", "A keeper", "Under the keeper turning in the portrait.");

    public readonly Stage Stage;

    private readonly Game _game;
    private readonly UIManager _ui;
    private MarkerHandle _bell;
    private int _noted;

    public CourtyardInterface(Game game, UIManager ui)
        : base("interface")
    {
        _game = game;
        _ui = ui;
        RunsWhilePaused = true;
        ui.Views.AddSource(typeof(CourtyardInterface).Assembly, null);
        View notes = ui.Views.Load("Views/Notes.xaml", ui.Hud.Notes);
        ui.Hud.Place(HudPlaceType.BottomLeft, notes, 0);
        StageDescription description = new StageDescription(StageLayer);
        description.Mood = "Moods/Evening.slmood";
        Stage = ui.Stages.Create(StagePath, description);
        Labelled portrait = new Labelled(game.Texts.Get(in KeeperName), Stage);
        View view = ui.Views.Load("Views/Portrait.xaml", portrait);
        ui.Hud.Place(HudPlaceType.TopRight, view, 0);
    }

    /// <summary>Where the bell's marker stands, as the interface was last laid out.</summary>
    public bool TryGetBellPlace(out MarkerPlace place)
    {
        return _ui.Markers.TryGetPlace(_bell, out place);
    }

    /// <summary>Tells the bell's ringing in the HUD's notes.</summary>
    public void Ring()
    {
        _ui.Hud.Notes.Post(in Ringing, null, NoteSeconds);
    }

    public override void Update(in FrameTime time)
    {
        NoteQueue notes = _ui.Hud.Notes;
        if (notes.Count > _noted)
        {
            Note newest = notes.Slots[notes.Count - 1];
            ReportSystem.Print(in time, "the HUD tells: " + newest.Text);
        }

        _noted = notes.Count;
        if (_ui.Markers.Contains(_bell))
        {
            return;
        }

        Entity bell = _game.Names.Find(BellId);
        if (bell.IsNone)
        {
            return;
        }

        Labelled label = new Labelled(_game.Texts.Get(in BellName), null);
        View view = _ui.Views.Load("Views/BellMarker.xaml", label);
        _bell = _ui.Markers.Add(bell, 1.4f, view);
        _ui.Markers.SetKeptOnScreen(_bell, true);
    }

    /// <summary>A name, and the stage it names.</summary>
    public sealed class Labelled
    {
        public Labelled(string name, Stage? stage)
        {
            Name = name;
            Stage = stage;
        }

        public string Name { get; }

        public Stage? Stage { get; }
    }
}
