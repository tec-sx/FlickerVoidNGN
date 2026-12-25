using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Settings;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Tools;

/// <summary>
/// The one list of the editor's tools: what each adds in Greybox, the kinds whose entities Greybox picks, and the kinds whose edits
/// are shown at once by reading the one row again instead of loading the scene, every tool's key bindings, and what each adds to
/// the settings page. The Greybox base adds itself first; the Architect and
/// later tools add themselves the same way.
/// </summary>
public sealed class EditorTools
{
    private readonly List<AddEntry> _entries = new List<AddEntry>();
    private readonly HashSet<string> _liveKinds = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<string> _shapeKinds = new List<string>();
    private readonly KeyBindings _bindings = new KeyBindings();
    private readonly List<ISettingsProvider> _settings = new List<ISettingsProvider>();

    public EditorTools()
    {
        Landscape = new ModeTools(_bindings, "Landscape");
        Paint = new ModeTools(_bindings, "Paint");
    }

    /// <summary>The list with the Greybox base's shapes in it.</summary>
    public static EditorTools CreateDefault()
    {
        EditorTools tools = new EditorTools();
        ViewportBindings.Register(tools.Bindings);
        tools.AddSettings(new GraphicsSettings());
        tools.AddSettings(new KeyBindingSettings());
        GreyboxTools.Register(tools);
        Props.PropTools.Register(tools);
        Architect.ArchitectTools.Register(tools);
        BrushKeys.Register(tools.Bindings);
        TerrainTools.Register(tools);
        FoliageTools.Register(tools);
        Water.WaterTools.Register(tools);
        PaintTools.Register(tools);
        Senses.SensesTools.Register(tools);
        Vehicles.VehicleDriveKeys.Register(tools.Bindings);
        Acts.ActKeys.Register(tools.Bindings);
        return tools;
    }

    /// <summary>
    /// The Landscape mode's tools, which the systems with something in the landscape add. Its groups stand so: Sculpt 10, Paint 20,
    /// Shape 30, Water 40, Foliage 50.
    /// </summary>
    public ModeTools Landscape { get; }

    /// <summary>The Paint mode's tools: the brushes of the painted layers.</summary>
    public ModeTools Paint { get; }

    /// <summary>Every tool's keys, in sections by tool.</summary>
    public KeyBindings Bindings
    {
        get { return _bindings; }
    }

    /// <summary>What the tools add to the settings page, in the order added.</summary>
    public IReadOnlyList<ISettingsProvider> Settings
    {
        get { return _settings; }
    }

    /// <summary>Adds a tool's or an extension's categories and sections to the settings page.</summary>
    public void AddSettings(ISettingsProvider settings)
    {
        _settings.Add(settings);
    }

    /// <summary>What Greybox adds, in the order added, its right-click menu grouped by heading.</summary>
    public IReadOnlyList<AddEntry> Entries
    {
        get { return _entries; }
    }

    /// <summary>Adds what a tool adds, with a binding in the tool's section (its default key, or none for the person to bind).</summary>
    public void Add(AddEntry entry, string section)
    {
        KeyChord chord = KeyChord.None;
        if (entry.DefaultKey is not null)
        {
            chord = new KeyChord(entry.DefaultKey.Value);
        }

        entry.Binding = _bindings.Add(section, entry.Name, entry.Name, chord);
        _entries.Add(entry);
    }

    /// <summary>Edits of rows of the kind are shown at once, the row read again by its kind.</summary>
    public void AddLiveKind(string kind)
    {
        _liveKinds.Add(kind);
    }

    /// <summary>Entities with a row of the kind are shapes: Greybox picks them, and nothing else.</summary>
    public void AddShapeKind(string kind)
    {
        if (!_shapeKinds.Contains(kind))
        {
            _shapeKinds.Add(kind);
        }
    }

    public bool IsLive(string kind)
    {
        return _liveKinds.Contains(kind);
    }

    public bool IsShape(SceneEntity entity)
    {
        for (int index = 0; index < _shapeKinds.Count; index++)
        {
            if (entity.Entry[_shapeKinds[index]] is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The entry the key adds, or null.</summary>
    public AddEntry? FindByKey(ViewportKey key, ChordModifiers modifiers)
    {
        for (int index = 0; index < _entries.Count; index++)
        {
            AddEntry entry = _entries[index];
            if (entry.Binding is not null && entry.Binding.Chord.Matches(key, modifiers))
            {
                return entry;
            }
        }

        return null;
    }
}
