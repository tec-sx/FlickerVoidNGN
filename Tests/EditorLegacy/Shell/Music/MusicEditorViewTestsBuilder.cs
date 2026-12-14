using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Tags;
using FlickerVoid.EditorLegacy.Music;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Serialization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EditorLegacy.Tests.Music;

/// <summary>
/// Shows the arrangement editor in a headless window 1200 by 800 with its side column beside it, with nothing to play it through, over the Street arrangement at
/// 96 BPM: the cues Street (bars 1 to 8) and Inn (9 to 12), and the layers Bass (a clip over 16 bars, picking from the group
/// Bass), Drums (a fill-in to Inn) and Pad (played on request).
/// </summary>
internal sealed class MusicEditorViewTestsBuilder
{
    /// <summary>The options a game with audio reads its data with, so a layer's values have their types as in the editor.</summary>
    private static readonly Lazy<JsonSerializerOptions> GameOptions = new(() =>
    {
        Game game = new(NullLoggerFactory.Instance);
        game.Data.AddResolver(AudioJsonContext.Default);
        return game.Data.Options;
    });

    private readonly Dictionary<string, byte[]> _files = [];

    private Window? _window;

    /// <summary>The project's sound files and sounds; the bass's two are in the group <c>Sound.Bass</c>, which the Bass layer picks from.</summary>
    public List<string> Sounds { get; } = ["Bass.wav", "BassWalk.wav", "Bass.fvsound", "BassWalk.fvsound"];

    public TagCatalog Tags { get; } = new();

    public MusicArrangement Arrangement { get; } = new()
    {
        Tempo = 96,
        Cues = [new MusicCue { Name = "Street", Bar = 1, Bars = 8 }, new MusicCue { Name = "Inn", Bar = 9, Bars = 4 }],
        Layers =
        [
            new MusicLayer { Name = "Bass", Group = new Tag("Sound.Bass"), Clips = [new MusicClip { Sound = "Bass.wav", Bar = 1, Bars = 16 }] },
            new MusicLayer { Name = "Drums", Fills = [new MusicFill { Cue = "Inn", Kind = MusicFillKind.In, Sound = "DrumsFillIn.wav" }] },
            new MusicLayer { Name = "Pad", Triggers = [new Tag("Music.Pad")] },
        ],
        Shots = [new MusicShot { Name = "KeyFound", Sound = "KeyFound.wav", Blocks = [new MusicShotBlock { Bar = 3 }] }],
    };

    public MusicEditorViewModel Editor { get; private set; } = null!;

    public MusicEditorView View { get; private set; } = null!;

    /// <summary>The side column beside the editor, 320 wide, as the main window shows it.</summary>
    public MusicSideView Side { get; private set; } = null!;

    public async Task Run(Action test)
    {
        await HeadlessEditor.Session.Dispatch(
            () =>
            {
                Show();
                test();
                _window!.Close();
            },
            CancellationToken.None);
    }

    public static void Settle() => Dispatcher.UIThread.RunJobs();

    public T Find<T>(string name)
        where T : Control
    {
        return View.GetVisualDescendants().OfType<T>().First(control => control.Name == name);
    }

    public IReadOnlyList<T> FindAll<T>()
        where T : Control
    {
        return View.GetVisualDescendants().OfType<T>().ToList();
    }

    /// <summary>A named control of the side column.</summary>
    public T FindSide<T>(string name)
        where T : Control
    {
        return Side.GetVisualDescendants().OfType<T>().First(control => control.Name == name);
    }

    /// <summary>Turns the wheel over a point of a control, a notch down for a negative step.</summary>
    public void Wheel(Control control, Point at, double step, RawInputModifiers keys = RawInputModifiers.None)
    {
        Point point = control.TranslatePoint(at, _window!)!.Value;
        _window!.MouseWheel(point, new Vector(0, step), keys);
        Settle();
    }

    /// <summary>Presses a key on the focused control.</summary>
    public void Press(PhysicalKey key)
    {
        _window!.KeyPressQwerty(key, RawInputModifiers.None);
        _window!.KeyReleaseQwerty(key, RawInputModifiers.None);
        Settle();
    }

    public void Click(Control control, Point at)
    {
        Point point = control.TranslatePoint(at, _window!)!.Value;
        _window!.MouseDown(point, MouseButton.Left);
        _window!.MouseUp(point, MouseButton.Left);
        Settle();
    }

    /// <summary>Moves the pointer over a point of the control with no button held.</summary>
    public void Move(Control control, Point at)
    {
        Point point = control.TranslatePoint(at, _window!)!.Value;
        _window!.MouseMove(point, RawInputModifiers.None);
        Settle();
    }

    /// <summary>Presses and releases the right button over a point of the control, which asks for its menu.</summary>
    public void RightClick(Control control, Point at)
    {
        Point point = control.TranslatePoint(at, _window!)!.Value;
        _window!.MouseDown(point, MouseButton.Right);
        _window!.MouseUp(point, MouseButton.Right);
        Settle();
    }

    /// <summary>Presses, drags and releases the left button between two points of the control.</summary>
    public void Drag(Control control, Point from, Point to)
    {
        Point start = control.TranslatePoint(from, _window!)!.Value;
        Point end = control.TranslatePoint(to, _window!)!.Value;
        _window!.MouseDown(start, MouseButton.Left);
        _window!.MouseMove(end, RawInputModifiers.LeftMouseButton);
        _window!.MouseUp(end, MouseButton.Left);
        Settle();
    }

    /// <summary>Clicks the left button twice at one point of the control, as a double click.</summary>
    public void DoubleClick(Control control, Point at)
    {
        Point point = control.TranslatePoint(at, _window!)!.Value;
        _window!.MouseDown(point, MouseButton.Left);
        _window!.MouseUp(point, MouseButton.Left);
        _window!.MouseDown(point, MouseButton.Left);
        _window!.MouseUp(point, MouseButton.Left);
        Settle();
    }

    /// <summary>Presses, drags and releases the middle button between two points of the control.</summary>
    public void MiddleDrag(Control control, Point from, Point to)
    {
        Point start = control.TranslatePoint(from, _window!)!.Value;
        Point end = control.TranslatePoint(to, _window!)!.Value;
        _window!.MouseDown(start, MouseButton.Middle);
        _window!.MouseMove(end, RawInputModifiers.MiddleMouseButton);
        _window!.MouseUp(end, MouseButton.Middle);
        Settle();
    }

    /// <summary>Where a control's top left is in another's.</summary>
    public static Point PlaceOf(Control control, Control within) => control.TranslatePoint(new Point(0, 0), within)!.Value;

    private void Show()
    {
        JsonSerializerOptions options = GameOptions.Value;
        JsonTypeInfo arrangementType = options.GetTypeInfo(typeof(MusicArrangement));
        JsonTypeInfo layerType = options.GetTypeInfo(typeof(MusicLayer));
        ClipCatalog catalog = new(_ => null);
        Tags.Load(["Sound.Bass"]);
        _files["Bass.fvsound"] = Encoding.UTF8.GetBytes("""{ "files": [ "Bass.wav" ], "group": "Sound.Bass" }""");
        _files["BassWalk.fvsound"] = Encoding.UTF8.GetBytes("""{ "files": [ "BassWalk.wav" ], "group": "Sound.Bass" }""");
        MusicEditorServices services = new()
        {
            Sounds = () => Sounds,
            ReadFile = path => _files.GetValueOrDefault(path),
            WriteFile = (path, bytes) => _files[path] = bytes,
            Tags = Tags,
        };
        Editor = new MusicEditorViewModel("Music/Street.fvmusic", "Street", Arrangement, arrangementType, layerType, () => { }, catalog, services);
        View = new MusicEditorView { DataContext = Editor };
        Side = new MusicSideView { DataContext = Editor, Width = 320 };
        DockPanel.SetDock(Side, Dock.Right);
        DockPanel both = new() { Children = { Side, View } };
        _window = new Window { Content = both, Width = 1520, Height = 800 };
        _window.Show();
        Settle();
        Editor.Timeline.Range.Show(0, 16);
        Settle();
    }
}
