using System;
using Straylight.Engine.Graphics;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Sound;

namespace Straylight.Engine;

/// <summary>The recipe for an engine: which parts it makes and with what, filled in before <see cref="EngineCore.Create"/>.</summary>
public sealed class EngineOptions
{
    public LogOptions Log;
    public MemoryOptions Memory;
    public ResourceOptions Resources;

    /// <summary>Null: no window and no GPU, as for tools and most tests.</summary>
    public GraphicsOptions? Graphics;

    /// <summary>Null: no sound. Without a device, the program pulls the sound itself, as tests do.</summary>
    public SoundOptions? Sound;

    /// <summary>Keyboard, mouse and gamepads; the window feeds them when there is one.</summary>
    public bool Input;

    /// <summary>Worker threads; -1 is all cores but two, 0 runs every job on the caller, as tests want.</summary>
    public int Workers;

    /// <summary>The clock moves only when a test moves it.</summary>
    public bool ManualTime;

    /// <summary>The game's settings, a path for the Resource Manager, read before the managers start; null for none.</summary>
    public string? SettingsFile;

    /// <summary>The player's settings, read over the game's; null for none.</summary>
    public string? UserSettingsFile;

    /// <summary>Settings for this run alone, laid over both files as they are given: <c>r.VSync=true</c>, a variable's name and its value.</summary>
    public string[] RunSettings;

    public EngineOptions()
    {
        Log = new LogOptions();
        Log.RecordCrashes = true;
        Memory = new MemoryOptions();
        Resources = new ResourceOptions();
        RunSettings = Array.Empty<string>();
        Workers = -1;
    }
}
