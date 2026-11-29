using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Editor.Music;
using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Audio.Serialization;
using FlickerVoid.Engine.Gameplay.Tags;
using FlickerVoid.Engine.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.Editor.Tests.Music;

/// <summary>
/// Shows the arrangement editor in a headless window 1200 by 800, with nothing to play it through, over the Street arrangement at
/// 96 BPM: the cues Street (bars 1 to 8) and Inn (9 to 12), and the layers Bass (a clip over 16 bars), Drums (a fill-in to Inn)
/// and Pad (played on request).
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

    private Window? _window;

    public MusicArrangement Arrangement { get; } = new()
    {
        Tempo = 96,
        Cues = [new MusicCue { Name = "Street", Bar = 1, Bars = 8 }, new MusicCue { Name = "Inn", Bar = 9, Bars = 4 }],
        Layers =
        [
            new MusicLayer { Name = "Bass", Clips = [new MusicClip { Sound = "Bass.wav", Bar = 1, Bars = 16 }] },
            new MusicLayer { Name = "Drums", Fills = [new MusicFill { Cue = "Inn", Kind = MusicFillKind.In, Sound = "DrumsFillIn.wav" }] },
            new MusicLayer { Name = "Pad", Triggers = [new Tag("Music.Pad")] },
        ],
    };

    public MusicEditorViewModel Editor { get; private set; } = null!;

    public MusicEditorView View { get; private set; } = null!;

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

    /// <summary>Where a control's top left is in another's.</summary>
    public static Point PlaceOf(Control control, Control within) => control.TranslatePoint(new Point(0, 0), within)!.Value;

    private void Show()
    {
        JsonSerializerOptions options = GameOptions.Value;
        JsonTypeInfo arrangementType = options.GetTypeInfo(typeof(MusicArrangement));
        JsonTypeInfo layerType = options.GetTypeInfo(typeof(MusicLayer));
        ClipCatalog catalog = new(_ => null);
        Editor = new MusicEditorViewModel("Music/Street.fvmusic", "Street", Arrangement, arrangementType, layerType, () => { }, catalog);
        View = new MusicEditorView { DataContext = Editor };
        _window = new Window { Content = View, Width = 1200, Height = 800 };
        _window.Show();
        Settle();
        Editor.Timeline.Range.Show(0, 16);
        Settle();
    }
}
