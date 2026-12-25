using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Samplers;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Time;
using Straylight.Framework.Animation;
using Straylight.Framework.Direction;
using Straylight.Framework.Elements;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Lights;
using Straylight.Framework.Input;
using Straylight.Framework.Painting.Outlines;
using Straylight.Framework.Scenes;
using Straylight.Framework.Texts;
using Straylight.Framework.UI.Drawing;
using Straylight.Framework.UI.Markers;
using Straylight.Framework.UI.Menus;
using Straylight.Framework.UI.Notes;
using Straylight.Framework.UI.Preview;
using Straylight.Framework.UI.Screens;
using Straylight.Framework.UI.Stages;

namespace Straylight.Framework.UI;

/// <summary>
/// The interface's machinery: the game's views and styles, the screen they show on, laid out for <see cref="LayoutSize"/> and scaled to
/// the window, and what a kit puts an interface together from: menus, notes, markers and stages. It names nothing a player meets. It
/// reads the mouse before the actions are, as the pointer over a view keeps the buttons from the game, and updates the views late in
/// the frame, after the camera moved. Pattern: Facade.
/// </summary>
public sealed class UIManager : IDisposable
{
    /// <summary>The player's interface size, a factor on the scale that fits the layout to the screen.</summary>
    public const string SizeVariable = "ui.Size";

    private const float LeastSize = 0.25f;
    private const float MostSize = 4;

    /// <summary>The views' files, styles, icons and fonts, and what is wrong with them.</summary>
    public readonly ViewLibrary Views;

    /// <summary>The views on the player's screen: a game shows its models here, in the order of <see cref="ViewOrders"/>.</summary>
    public readonly ViewScreen Screen;

    public readonly NoteQueue Notes;
    public readonly WorldMarkers Markers;
    public readonly MenuStack Menus;

    /// <summary>The views on surfaces in the world.</summary>
    public readonly WorldScreens Screens;
    public readonly StageList Stages;

    /// <summary>The views shown one at a time without the game, in place of <see cref="Screen"/> while it is on.</summary>
    public readonly ViewPreview Preview;

    /// <summary>The size the views are laid out for: the screen shows it scaled by the smaller of its width and height over it.</summary>
    public Vector2 LayoutSize = new Vector2(1920, 1080);

    /// <summary>What the last frame cost and showed.</summary>
    public UIStatistics Statistics;

    private readonly ActionManager _actions;
    private readonly InputManager _input;
    private readonly TextManager _texts;
    private readonly ConfigVariable _size;
    private readonly LogCategory _log;
    private readonly AssemblyViews _files;
    private readonly List<string> _saved = new List<string>();
    private readonly PictureTable? _pictures;
    private readonly RenderManager? _render;
    private readonly UIPass? _pass;
    private readonly FieldKeys _fieldKeys;
    private ViewScreen _shown;
    private Vector2 _point;
    private string _culture;
    private bool _hasLongTexts;
    private int _problemVersion;
    private int _problemsTold;
    private bool _isToldOver;
    private bool _isKeyboardTaken;
    private bool _disposed;

    /// <summary>
    /// With a render manager and the Engine's graphics the views are drawn over the main view, and the stages by views of their own;
    /// without, they run unseen, as in tests and on a server.
    /// </summary>
    public UIManager(
        RenderManager? render,
        GraphicsManager? graphics,
        ActionManager actions,
        InputManager input,
        EntityManager entities,
        SceneManager scenes,
        ComponentKinds kinds,
        TransformManager transforms,
        AnimationManager animation,
        LightingManager lighting,
        DirectionManager? direction,
        TextManager texts,
        ResourceManager resources,
        ConfigurationManager configuration,
        LogCategory log)
    {
        _actions = actions;
        _input = input;
        _texts = texts;
        _culture = texts.Culture;
        _log = log;
        ConfigVariable? size = configuration.FindVariable(SizeVariable);
        if (size is null)
        {
            size = ConfigVariable.CreateNumber(SizeVariable, "The interface's size: 1 fits its layout to the screen", 1, LeastSize, MostSize);
            configuration.Add(size);
        }

        _size = size;
        Window? window = null;
        if (graphics is not null)
        {
            window = graphics.Window;
        }

        _fieldKeys = new FieldKeys(input, window);
        _files = new AssemblyViews();
        GpuSampler? sampler = null;
        if (render is not null && graphics is not null)
        {
            _render = render;
            _pictures = new PictureTable(graphics.Device, _files);
            sampler = _pictures.Clamped;
        }

        OutlineTable outlines = new OutlineTable();
        Views = new ViewLibrary(_files, outlines, _pictures, texts);
        Screen = new ViewScreen(Views);
        _shown = Screen;
        Preview = new ViewPreview(Views, _files);
        Notes = new NoteQueue();
        Markers = new WorldMarkers(Screen, actions.Pointer, transforms);
        Menus = new MenuStack(Screen, Views.Problems, actions);
        Stages = new StageList(entities, scenes, kinds, transforms, animation, lighting, render, sampler, direction, log);
        Screens = new WorldScreens(Views, entities, transforms, actions.Pointer, render, graphics);
        kinds.Register(new ScreenKind(Screens));
        if (render is not null && graphics is not null)
        {
            _pass = new UIPass(graphics, resources, render.MainView.Renderer.ColorFormat, Screen, outlines, Stages, Screens);
            render.AddOverlay(_pass);
        }

        Resize();
    }

    /// <summary>For a game without an interface: its kinds are read and kept by nothing, quietly, so the same scenes load with and without it.</summary>
    public static void LeaveOut(ComponentKinds kinds)
    {
        kinds.LeaveOut(TurntableKind.Key);
        kinds.LeaveOut(ScreenKind.Key);
    }

    /// <summary>Whether the pointer was over a view, or holds something of one, when the devices were last read.</summary>
    public bool IsPointerOver
    {
        get
        {
            return _isToldOver;
        }
    }

    /// <summary>The views the player sees and the mouse is for: those of <see cref="Screen"/>, or the one tried.</summary>
    public ViewScreen Shown
    {
        get
        {
            if (Preview.IsOn)
            {
                return Preview.Screen;
            }

            return Screen;
        }
    }

    /// <summary>
    /// Adds the views, styles, icons and fonts that ship inside an assembly. The one added last is asked first, so a game's file stands
    /// in for a kit's of the same path. In a development build they are read from the folder it was built from, and again as they are
    /// saved.
    /// </summary>
    public void AddViews(Assembly assembly)
    {
        _files.Add(assembly);
        _saved.Clear();
        Views.Reload(_saved);
    }

    /// <summary>
    /// Where one of the views' files is written on the disk of a development build, or null; <c>Pages/Items.slstyle</c> is how a view
    /// and what is wrong with it name one.
    /// </summary>
    public string? FindSource(string path)
    {
        return _files.FindSource(path);
    }

    /// <summary>
    /// Hands the frame's mouse to the views before the actions are read: over a view it keeps its buttons and wheel from the game. A view
    /// tried in the game's place gets the arrow keys and Enter too, and the game none of either.
    /// </summary>
    public void ReadDevices()
    {
        Resize();
        ViewScreen shown = Shown;
        if (shown != _shown)
        {
            _shown.LeavePointer();
            _shown.StopWriting(true);
            Screens.LeavePointer();
            _shown = shown;
        }

        int others = _actions.Pointer.Overs;
        if (_isToldOver)
        {
            others--;
        }

        bool isOver = Preview.IsOn;
        if (others > 0 && !_shown.IsPointerHeld)
        {
            // Over a page that lies over the views, such as the debug page.
            _shown.LeavePointer();
            Screens.LeavePointer();
            _point = _input.MousePosition;
            if (_input.WasPressed(MouseButton.Left))
            {
                _shown.StopWriting(true);
                Screens.StopWriting(null);
            }
        }
        else
        {
            ReadEvents();
            isOver |= _shown.IsPointerOver || Screens.IsPointerOver;
        }

        // The key that ends the writing is the field's too, so it is no action's until it was let go.
        bool takesKeyboard = Preview.IsOn || FindWritten() != null;
        ReadKeys();
        takesKeyboard |= FindWritten() != null;
        if (takesKeyboard != _isKeyboardTaken)
        {
            _actions.CaptureKeyboard(takesKeyboard);
            _isKeyboardTaken = takesKeyboard;
        }

        // Told as it changes, so another interface over the game can tell the actions its own.
        if (isOver != _isToldOver)
        {
            _actions.Pointer.TellOver(isOver);
            _isToldOver = isOver;
        }
    }

    /// <summary>
    /// Reads the files saved again, has the views say everything again after the language changed, lets the top menu read its actions and
    /// the notes' time go by, places the markers where the camera sees their things this frame, wakes or stills the stages, then brings
    /// the views up to date. The seconds are real ones: menus, notes and stages run on while the game is paused.
    /// </summary>
    public void Update(float seconds)
    {
        long start = TimeManager.GetTimestamp();
        _saved.Clear();
        _files.CollectSaved(_saved);
        if (_saved.Count > 0)
        {
            Views.Reload(_saved);
            Preview.Reload(_saved);
        }

        if (!ReferenceEquals(_texts.Culture, _culture) || Views.HasLongTexts != _hasLongTexts)
        {
            _culture = _texts.Culture;
            _hasLongTexts = Views.HasLongTexts;
            Screen.Refresh();
            Preview.Screen.Refresh();
            Screens.Refresh();
        }

        Resize();
        Menus.Update(seconds);
        Notes.Update(seconds);
        Markers.Update();
        Stages.Update(seconds);
        Screen.Update(seconds);
        if (Preview.IsOn)
        {
            Preview.Screen.Update(seconds);
        }

        Screens.Update(seconds);
        TellProblems();
        Statistics.Reloaded = _saved.Count;
        Statistics.Views = Shown.Views.Count;
        Statistics.Markers = Markers.Count;
        Statistics.MarkersMoved = Markers.Moved;
        Statistics.Stages = Stages.Count;
        Statistics.StagesShown = Stages.Shown;
        Statistics.Screens = Screens.Count;
        Statistics.ScreensUpdated = Screens.Updated;
        Statistics.ScreensDrawn = Screens.Drawn;
        Statistics.Problems = Views.Problems.Messages.Count;
        if (_pass is not null)
        {
            Statistics.Redrawn = _pass.Redrawn;
            Statistics.Drawn = _pass.Drawn;
            Statistics.DrawMilliseconds = _pass.DrawMilliseconds;
        }

        Statistics.UpdateMilliseconds = TimeManager.GetMilliseconds(start, TimeManager.GetTimestamp());
    }

    /// <summary>
    /// Has another view than the main one draw the screens in the world while that one is off, as an editor's: the first made of those
    /// that show the world, so every one of them finds the screens drawn.
    /// </summary>
    public void DrawScreensWith(Renderer renderer)
    {
        ScreensPass pass = new ScreensPass(_pass!);
        renderer.AddPass(pass);
        Screens.AreDrawnFirst = true;
    }

    /// <summary>Takes off the markers and the screens of the things destroyed.</summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        Markers.RemoveDestroyed(destroyed);
        Screens.RemoveDestroyed(destroyed);
    }

    /// <summary>Whether the views are drawn: there is a main view to lay them over.</summary>
    public bool IsDrawn
    {
        get
        {
            return _pass is not null;
        }
    }

    /// <summary>The interface's last drawing on the GPU, or null before the first or when it isn't drawn.</summary>
    internal GpuTexture? Drawing
    {
        get
        {
            if (_pass is null)
            {
                return null;
            }

            return _pass.Texture;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_pass is not null)
        {
            _render!.RemoveOverlay(_pass);
            _pass.Dispose();
        }

        Screens.Dispose();
        Stages.Dispose();
        if (_pictures is not null)
        {
            _pictures.Dispose();
        }

        _files.Dispose();
    }

    // The views with a field the player writes in: those on the player's screen before one in the world.
    private ViewScreen? FindWritten()
    {
        if (_shown.IsWriting)
        {
            return _shown;
        }

        return Screens.FindWritten();
    }

    // A field written in gets the keys, and a view tried in the game's place those that move the focus.
    private void ReadKeys()
    {
        ReadOnlySpan<InputEvent> events = _input.FrameEvents;
        for (int i = 0; i < events.Length; i++)
        {
            ViewScreen? written = FindWritten();
            if (written != null)
            {
                _fieldKeys.Read(written, events[i]);
            }
            else if (Preview.IsOn && events[i].Type == InputEventType.KeyDown)
            {
                Preview.Press((Key)events[i].Code);
            }
        }
    }

    private void ReadEvents()
    {
        Vector2 point = _point;
        ReadOnlySpan<InputEvent> events = _input.FrameEvents;
        for (int i = 0; i < events.Length; i++)
        {
            Read(events[i], ref point);
        }

        _point = _input.MousePosition;
        MovePointer(_point);
    }

    // The views are told where the mouse is only as something happens there: a fast one moves many times a frame.
    private void Read(in InputEvent item, ref Vector2 point)
    {
        switch (item.Type)
        {
            case InputEventType.MouseMoved:
                point = new Vector2(item.X, item.Y);
                break;
            case InputEventType.ButtonDown:
                if ((MouseButton)item.Code == MouseButton.Left)
                {
                    MovePointer(point);
                    _shown.PressPointer();
                    Screens.PressPointer();
                }

                break;
            case InputEventType.ButtonUp:
                if ((MouseButton)item.Code == MouseButton.Left)
                {
                    MovePointer(point);
                    _shown.ReleasePointer();
                    Screens.ReleasePointer();
                }

                break;
            case InputEventType.Scrolled:
                MovePointer(point);
                _shown.TurnWheel(item.X);
                Screens.TurnWheel(item.X);
                break;
            case InputEventType.FocusLost:
                // What was held is let go away from everything, so nothing is pressed by it.
                _shown.LeavePointer();
                Screens.LeavePointer();
                break;
        }
    }

    // What lies over the picture comes before what stands in it.
    private void MovePointer(Vector2 point)
    {
        if (Preview.IsOn)
        {
            Preview.Screen.MovePointer(point - Preview.Corner);
            return;
        }

        Screen.MovePointer(point);
        Screens.MovePointer(point, Screen.IsPointerOver);
    }

    private void Resize()
    {
        int width = _actions.Pointer.ScreenWidth;
        int height = _actions.Pointer.ScreenHeight;
        float scale = 1;
        if (LayoutSize.X > 0 && LayoutSize.Y > 0)
        {
            scale = MathF.Min(width / LayoutSize.X, height / LayoutSize.Y);
        }

        scale *= _size.Number;
        Vector2 size = new Vector2(width, height) / scale;
        Screen.Resize(size, scale);
        if (_pass is not null)
        {
            _pass.Screen = Shown;
            _pass.X = 0;
            _pass.Y = 0;
            _pass.Width = width;
            _pass.Height = height;
            _pass.Backdrop = Vector4.Zero;
        }

        if (!Preview.IsOn)
        {
            return;
        }

        Preview.Fit(width, height, LayoutSize);
        if (_pass is not null)
        {
            _pass.X = (int)Preview.Corner.X;
            _pass.Y = (int)Preview.Corner.Y;
            _pass.Width = (int)Preview.Area.X;
            _pass.Height = (int)Preview.Area.Y;
            if (Preview.HasBackdrop)
            {
                _pass.Backdrop = Preview.Backdrop;
            }
        }
    }

    /// <summary>Shows each view once by itself, with its sample, and tells what is wrong with them; how many there are.</summary>
    public int CheckViews()
    {
        Preview.FindViews();
        for (int i = 0; i < Preview.Views.Count; i++)
        {
            Preview.Show(Preview.Views[i]);
        }

        int count = Preview.Views.Count;
        Preview.Close();
        TellProblems();
        return count;
    }

    // Each problem once; they are told again after files were read again, as what is still wrong with them then is.
    private void TellProblems()
    {
        ViewProblems problems = Views.Problems;
        if (problems.Version == _problemVersion)
        {
            return;
        }

        _problemVersion = problems.Version;
        if (_saved.Count > 0 || problems.Messages.Count < _problemsTold)
        {
            _problemsTold = 0;
        }

        for (int i = _problemsTold; i < problems.Messages.Count; i++)
        {
            _log.Write(LogLevel.Error, problems.Messages[i]);
        }

        _problemsTold = problems.Messages.Count;
    }
}
