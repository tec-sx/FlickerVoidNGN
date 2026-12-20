using System.Text.Json.Serialization;

using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Persistence.Layout;

/// <summary>The editor's layout file: how the user arranged the main window's panels.</summary>
public sealed class EditorLayoutFile
{
    /// <summary>Whether the outliner is over the context panel instead of under it.</summary>
    public bool PanelsSwapped { get; set; }

    /// <summary>Whether the content drawer is open.</summary>
    public bool ContentOpen { get; set; }

    /// <summary>The content drawer's height.</summary>
    public double ContentHeight { get; set; } = EditorLayout.DefaultContentHeight;

    /// <summary>The Day dock's height.</summary>
    public double DayDockHeight { get; set; } = EditorLayout.DefaultDayDockHeight;

    /// <summary>The side column's width.</summary>
    public double SideWidth { get; set; } = EditorLayout.DefaultSideWidth;

    /// <summary>The height of the music editor's dock under its lanes.</summary>
    public double MusicDockHeight { get; set; } = EditorLayout.DefaultMusicDockHeight;

    public int AudioBufferFrames { get; set; } = EditorLayout.DefaultAudioBufferFrames;

    /// <summary>How the viewport draws the scene in Composition.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ViewportShading>))]
    public ViewportShading CompositionShading { get; set; } = ViewportShading.Game;

    /// <summary>How the viewport draws the scene in Greybox.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ViewportShading>))]
    public ViewportShading GreyboxShading { get; set; } = ViewportShading.Greybox;

    /// <summary>The key bindings changed from their defaults, by binding id ("Mesh.Extrude"), each as "B" or "Ctrl+R".</summary>
    public Dictionary<string, string> KeyBindings { get; set; } = [];

    /// <summary>The Timelines view's stand-ins: by setup, timeline and binding, the entity each binding is previewed with.</summary>
    public Dictionary<string, Dictionary<string, Dictionary<string, TimelineStandIn>>> TimelineStandIns { get; set; } = [];
}
