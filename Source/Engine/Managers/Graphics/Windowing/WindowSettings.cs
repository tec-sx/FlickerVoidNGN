using System;

using Straylight.Engine.Services.Configuration;

namespace Straylight.Engine.Managers.Graphics.Windowing;

/// <summary>
/// The window's mode and size as configuration variables (<c>window.Mode</c>, <c>window.Size</c>), which settings files keep and the
/// window follows as they change.
/// </summary>
public sealed class WindowSettings
{
    public readonly ConfigVariable Mode;
    public readonly ConfigVariable Size;

    private WindowMode _mode;
    private WindowSize _size;

    /// <summary>Settings whose size is, until they say otherwise, the one the window opened at.</summary>
    public WindowSettings(WindowMode mode, WindowSize openedAt)
    {
        _mode = mode;
        _size = openedAt;
        Mode = ConfigVariable.CreateChoice("window.Mode", "How the window shows: Windowed, Borderless (over the whole display) or Fullscreen (the display at window.Size).", mode);
        Size = ConfigVariable.CreateText("window.Size", "The window's size in a frame or fullscreen, such as 1920x1080; a borderless window takes its display's.", openedAt.ToString());
        Mode.Changed += OnChanged;
        Size.Changed += OnChanged;
    }

    /// <summary>Raised when either variable is set to a value the window can take.</summary>
    public event Action? Changed;

    /// <summary>The mode as last set.</summary>
    public WindowMode CurrentMode => _mode;

    /// <summary>The size as last set to a valid size; a text that is no size leaves it.</summary>
    public WindowSize CurrentSize => _size;

    public void Register(ConfigurationManager configuration)
    {
        configuration.Add(Mode);
        configuration.Add(Size);
    }

    /// <summary>Shows the window as the variables say.</summary>
    public void Apply(Window window)
    {
        window.SetMode(_mode, _size);
    }

    private void OnChanged(ConfigVariable variable)
    {
        _mode = (WindowMode)Mode.Integer;
        WindowSize size;
        if (WindowSize.TryParse(Size.Text, out size))
        {
            _size = size;
        }

        if (Changed != null)
        {
            Changed();
        }
    }
}
