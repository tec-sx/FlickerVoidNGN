namespace Straylight.Engine.Managers.Graphics.Windowing;

/// <summary>How the window shows.</summary>
public enum WindowMode : byte
{
    /// <summary>In a frame, at its size.</summary>
    Windowed,

    /// <summary>Without a frame over the whole display, at the display's size.</summary>
    Borderless,

    /// <summary>Alone on the display, which shows at the window's size.</summary>
    Fullscreen,
}
