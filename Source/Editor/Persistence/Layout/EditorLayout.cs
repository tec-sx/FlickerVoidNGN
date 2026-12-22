using System.Text.Json;

using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Persistence.Projects;

namespace Straylight.Editor.Persistence.Layout;

/// <summary>
/// How the user arranged the main window's panels, kept in a file of the user's (by default FlickerVoid/Editor/Layout.json in local
/// application data) so the next run opens the same way; a file that can't be read starts over.
/// </summary>
public sealed class EditorLayout
{
    public const double DefaultContentHeight = 318;

    public const double DefaultDayDockHeight = 300;

    public const double DefaultSideWidth = 320;

    public const double DefaultMusicDockHeight = 236;

    /// <summary>The least a remembered panel size can be, so a panel never comes back too small to grab.</summary>
    public const double MinimumSize = 120;

    public const int DefaultAudioBufferFrames = 1024;

    private readonly string _file;
    private readonly EditorLayoutFile _layout;
    private bool _resizing;
    private bool _pending;

    public EditorLayout(string file)
    {
        _file = file;
        _layout = Read(file);
    }

    /// <summary>Whether the outliner is over the context panel instead of under it; saved as it changes.</summary>
    public bool PanelsSwapped
    {
        get => _layout.PanelsSwapped;
        set
        {
            _layout.PanelsSwapped = value;
            Save();
        }
    }

    /// <summary>Whether the content drawer is open; saved as it changes.</summary>
    public bool ContentOpen
    {
        get => _layout.ContentOpen;
        set
        {
            _layout.ContentOpen = value;
            Save();
        }
    }

    /// <summary>The content drawer's height, never under <see cref="MinimumSize"/>; saved as it changes.</summary>
    public double ContentHeight
    {
        get => Math.Max(_layout.ContentHeight, MinimumSize);
        set
        {
            _layout.ContentHeight = value;
            Save();
        }
    }

    /// <summary>The Day dock's height, never under <see cref="MinimumSize"/>; saved as it changes.</summary>
    public double DayDockHeight
    {
        get => Math.Max(_layout.DayDockHeight, MinimumSize);
        set
        {
            _layout.DayDockHeight = value;
            Save();
        }
    }

    /// <summary>The side column's width, never under <see cref="MinimumSize"/>; saved as it changes.</summary>
    public double SideWidth
    {
        get => Math.Max(_layout.SideWidth, MinimumSize);
        set
        {
            _layout.SideWidth = value;
            Save();
        }
    }

    /// <summary>The height of the music editor's dock under its lanes, never under <see cref="MinimumSize"/>; saved as it changes.</summary>
    public double MusicDockHeight
    {
        get => Math.Max(_layout.MusicDockHeight, MinimumSize);
        set
        {
            _layout.MusicDockHeight = value;
            Save();
        }
    }

    /// <summary>The frames the music editor's sound device takes at a time; saved as it changes.</summary>
    public int AudioBufferFrames
    {
        get => _layout.AudioBufferFrames;
        set
        {
            _layout.AudioBufferFrames = value;
            Save();
        }
    }

    /// <summary>How the viewport draws the scene in Composition, the game's look at first; saved as it changes.</summary>
    public ViewportShading CompositionShading
    {
        get { return _layout.CompositionShading; }
        set
        {
            _layout.CompositionShading = value;
            Save();
        }
    }

    /// <summary>How the viewport draws the scene in Greybox, flat at first; saved as it changes.</summary>
    public ViewportShading GreyboxShading
    {
        get { return _layout.GreyboxShading; }
        set
        {
            _layout.GreyboxShading = value;
            Save();
        }
    }

    /// <summary>The entity the binding of the setup's timeline is previewed with, or null when none was chosen.</summary>
    public TimelineStandIn? GetStandIn(string setup, string timeline, string binding)
    {
        if (!_layout.TimelineStandIns.TryGetValue(setup, out Dictionary<string, Dictionary<string, TimelineStandIn>>? timelines)
            || !timelines.TryGetValue(timeline, out Dictionary<string, TimelineStandIn>? bindings))
        {
            return null;
        }

        return bindings.GetValueOrDefault(binding);
    }

    /// <summary>Keeps the entity the binding of the setup's timeline is previewed with; saved at once.</summary>
    public void SetStandIn(string setup, string timeline, string binding, TimelineStandIn standIn)
    {
        if (!_layout.TimelineStandIns.TryGetValue(setup, out Dictionary<string, Dictionary<string, TimelineStandIn>>? timelines))
        {
            timelines = [];
            _layout.TimelineStandIns[setup] = timelines;
        }

        if (!timelines.TryGetValue(timeline, out Dictionary<string, TimelineStandIn>? bindings))
        {
            bindings = [];
            timelines[timeline] = bindings;
        }

        bindings[binding] = standIn;
        Save();
    }

    /// <summary>The key bindings changed from their defaults, by binding id.</summary>
    public IReadOnlyDictionary<string, string> KeyBindings
    {
        get { return _layout.KeyBindings; }
    }

    /// <summary>Keeps the key bindings changed from their defaults; saved at once.</summary>
    public void SetKeyBindings(Dictionary<string, string> changes)
    {
        _layout.KeyBindings = changes;
        Save();
    }

    public static string GetDefaultFile()
    {
        string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(data, "FlickerVoid", "Editor", "Layout.json");
    }

    public void BeginResize()
    {
        _resizing = true;
    }

    public void EndResize()
    {
        _resizing = false;
        if (_pending)
        {
            Save();
        }
    }

    private void Save()
    {
        if (_resizing)
        {
            _pending = true;
            return;
        }

        string json = JsonSerializer.Serialize(_layout, EditorJsonContext.Default.EditorLayoutFile);
        string folder = Path.GetDirectoryName(_file)!;
        Directory.CreateDirectory(folder);
        File.WriteAllText(_file, json);
        _pending = false;
    }

    private static EditorLayoutFile Read(string file)
    {
        if (!File.Exists(file))
        {
            return new EditorLayoutFile();
        }

        try
        {
            string json = File.ReadAllText(file);
            EditorLayoutFile? read = JsonSerializer.Deserialize(json, EditorJsonContext.Default.EditorLayoutFile);
            return read ?? new EditorLayoutFile();
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            return new EditorLayoutFile();
        }
    }
}
