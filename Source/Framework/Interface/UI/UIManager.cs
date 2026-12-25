using System;
using System.Numerics;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Time;
using Straylight.Framework.Animation;
using Straylight.Framework.Direction;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Lights;
using Straylight.Framework.Input;
using Straylight.Framework.Scenes;
using Straylight.Framework.Texts;
using Straylight.Framework.UI.Controls;
using Straylight.Framework.UI.Drawing;
using Straylight.Framework.UI.Hud;
using Straylight.Framework.UI.Layers;
using Straylight.Framework.UI.Markers;
using Straylight.Framework.UI.Menus;
using Straylight.Framework.UI.Stages;
using Straylight.Framework.UI.Views;

namespace Straylight.Framework.UI;

/// <summary>
/// The interface's machinery, on NoesisGUI: views and their theme, the layers they are drawn in, laid out for <see cref="LayoutSize"/>
/// and scaled to the screen. It names nothing a player meets; kits put the interface together from it. It reads the devices before
/// the actions are (the pointer over a view keeps the mouse's buttons from the game, a text box in focus the keys) and updates its
/// views late in the frame, after the camera moved. Pattern: Facade.
/// </summary>
public sealed class UIManager : IDisposable
{
    /// <summary>The player's interface size, a factor on the scale that fits the layout to the screen.</summary>
    public const string SizeVariable = "ui.Size";

    public readonly ViewLibrary Views;
    public readonly LayerStack Layers;
    public readonly HudLayer Hud;
    public readonly WorldMarkers Markers;
    public readonly MenuStack Menus;
    public readonly StageList Stages;

    /// <summary>The size the views are laid out for: the screen shows it scaled by the smaller of its width and height over it.</summary>
    public Vector2 LayoutSize = new Vector2(1920, 1080);

    /// <summary>What the last frame cost and showed.</summary>
    public UIStatistics Statistics;

    private readonly ActionManager _actions;
    private readonly InputManager _input;
    private readonly ConfigVariable _size;
    private readonly UIScreen _screen;
    private readonly RenderManager? _render;
    private readonly UIPass? _pass;
    private readonly LogCategory _log;
    private readonly TextManager _texts;
    private string _culture;
    private bool _toldOver;
    private bool _toldCaptures;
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
        ConfigurationManager configuration,
        LogCategory log)
    {
        _actions = actions;
        _input = input;
        _log = log;
        NoesisHost.Start(log);
        if (graphics is not null)
        {
            NoesisHost.Window = graphics.Window;
        }

        ConfigVariable? size = configuration.FindVariable(SizeVariable);
        if (size is null)
        {
            size = ConfigVariable.CreateNumber(SizeVariable, "The interface's size: 1 fits its layout to the screen", 1);
            configuration.Add(size);
        }

        _size = size;
        _texts = texts;
        _culture = texts.Culture;
        WordsConverter.Texts = texts;
        Views = new ViewLibrary();
        _screen = new UIScreen(actions.Pointer.ScreenWidth, actions.Pointer.ScreenHeight);
        Layers = new LayerStack(_screen.Root);
        Hud = new HudLayer(Layers, texts);
        Markers = new WorldMarkers(Layers, actions.Pointer, transforms);
        Menus = new MenuStack(Layers, actions, texts, _screen);
        Stages = new StageList(entities, scenes, kinds, transforms, animation, lighting, render, direction, log);
        UpdateScale();
        if (render is not null && graphics is not null)
        {
            _render = render;
            _pass = new UIPass(graphics.Device, graphics.Shaders, render.MainView.Renderer.ColorFormat, _screen, Stages);
            render.AddOverlay(_pass);
        }
    }

    /// <summary>For a game without an interface: its kinds are read and kept by nothing, quietly, so the same scenes load with and without it.</summary>
    public static void LeaveOut(ComponentKinds kinds)
    {
        kinds.LeaveOut(TurntableKind.Key);
    }

    /// <summary>Pixels a unit of the layout: the screen against the layout size, times the player's size.</summary>
    public float Scale
    {
        get
        {
            return _screen.Scale;
        }
    }

    /// <summary>The screen's width in pixels, the pointer's.</summary>
    public int Width
    {
        get
        {
            return _screen.Width;
        }
    }

    public int Height
    {
        get
        {
            return _screen.Height;
        }
    }

    /// <summary>Whether the pointer was over a view that takes hits when the devices were last read.</summary>
    public bool IsPointerOver
    {
        get
        {
            return _screen.IsPointerOver;
        }
    }

    /// <summary>Whether a text box has the keyboard focus, so the keys go to it and drive no action.</summary>
    public bool CapturesKeyboard
    {
        get
        {
            return _screen.CapturesKeyboard;
        }
    }

    /// <summary>
    /// Hands the frame's mouse to the views, and the keys to a text box in focus, before the actions are read: the pointer over a
    /// view keeps the mouse's buttons and wheel from the game, and a text box in focus the keys.
    /// </summary>
    public void ReadDevices()
    {
        Pointer pointer = _actions.Pointer;
        _screen.Resize(pointer.ScreenWidth, pointer.ScreenHeight);
        UpdateScale();
        _screen.ReadDevices(_input);

        pointer.InterfaceShape = NoesisHost.Cursor;

        // Told as they change, so another interface over the game (a debug page) can tell the actions its own.
        bool over = _screen.IsPointerOver;
        if (over != _toldOver)
        {
            pointer.TellOver(over);
            _toldOver = over;
        }

        bool captures = _screen.CapturesKeyboard;
        if (captures != _toldCaptures)
        {
            _actions.CaptureKeyboard(captures);
            _toldCaptures = captures;
        }
    }

    /// <summary>
    /// Remakes the views whose files were saved, lets the views read their texts again after the language changed, lets the top menu read its actions, lets the notes' time go by, places the markers
    /// where the camera sees their things this frame, then moves the views' time on: bindings, layout, animations; last the stages
    /// are shown or hidden where their stage views now stand. The seconds are real ones: menus, notes and stages run on while the
    /// game is paused.
    /// </summary>
    public void Update(float seconds)
    {
        long start = TimeManager.GetTimestamp();
        Statistics.Reloaded = ViewSources.ReloadSaved();
        Layers.RemoveDisposed();
        if (!ReferenceEquals(_texts.Culture, _culture))
        {
            _culture = _texts.Culture;
            Views.Rebind();
            Menus.FocusAgain();
        }

        UpdateScale();
        float scale = _screen.Scale;
        Menus.Update(seconds);
        Hud.Update(seconds);
        Markers.Update(scale, new Vector2(_screen.Width / scale, _screen.Height / scale));
        _screen.Update(seconds);
        Menus.AfterLayout();
        Stages.Update(seconds);
        Statistics.Layers = Layers.Count;
        Statistics.Markers = Markers.Count;
        Statistics.MarkersMoved = Markers.Moved;
        Statistics.Stages = Stages.Count;
        Statistics.StagesShown = Stages.Shown;
        if (_pass is not null)
        {
            Statistics.Redrawn = _pass.Redrawn;
            Statistics.Drawn = _pass.Drawn;
            Statistics.DrawMilliseconds = _pass.DrawMilliseconds;
        }

        Statistics.Errors = NoesisHost.Errors;

        Statistics.UpdateMilliseconds = TimeManager.GetMilliseconds(start, TimeManager.GetTimestamp());
    }

    /// <summary>Takes off the markers of the things destroyed.</summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        Markers.RemoveDestroyed(destroyed);
    }

    /// <summary>Whether a layer that is not hidden lies over the screen: with none, nothing is drawn.</summary>
    internal bool HasVisibleLayers
    {
        get
        {
            return _screen.HasVisibleLayers;
        }
    }

    /// <summary>Whether the views are drawn: there is a main view to lay them over.</summary>
    public bool IsDrawn
    {
        get
        {
            return _pass is not null;
        }
    }

    /// <summary>Whether the pipelines that draw the interface are made.</summary>
    internal bool IsWarm
    {
        get
        {
            return _pass is not null && _pass.IsWarm;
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

    /// <summary>Whether a view that takes hits is at the pixel, from the screen's top left.</summary>
    public bool IsOverView(Vector2 pixel)
    {
        return _screen.IsOverControl((int)pixel.X, (int)pixel.Y);
    }

    /// <summary>The innermost element hit at the pixel, or null.</summary>
    internal object? FindTopElement(Vector2 pixel)
    {
        Noesis.Point point = new Noesis.Point(pixel.X / _screen.Scale, pixel.Y / _screen.Scale);
        Noesis.HitTestResult hit = Noesis.VisualTreeHelper.HitTest(_screen.Root, point);
        return hit.VisualHit;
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

        Stages.Dispose();
        Menus.Dispose();
        Hud.Dispose();
        _screen.Dispose();
        Views.RemoveSources();
        WordsConverter.Texts = null;
    }

    private void UpdateScale()
    {
        float fit = 1;
        if (LayoutSize.X > 0 && LayoutSize.Y > 0)
        {
            fit = MathF.Min(_screen.Width / LayoutSize.X, _screen.Height / LayoutSize.Y);
        }

        _screen.SetScale(fit * _size.Number);
    }
}
