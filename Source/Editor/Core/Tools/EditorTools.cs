using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Tools;

/// <summary>
/// The one list of the editor's tools: what each adds in Greybox, the kinds whose entities Greybox picks, and the kinds whose edits
/// are shown at once by reading the one row again instead of loading the scene. The Greybox base adds itself first; the Architect and
/// later tools add themselves the same way.
/// </summary>
public sealed class EditorTools
{
    private readonly List<AddEntry> _entries = new List<AddEntry>();
    private readonly HashSet<string> _liveKinds = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<string> _shapeKinds = new List<string>();

    /// <summary>The list with the Greybox base's shapes in it.</summary>
    public static EditorTools CreateDefault()
    {
        EditorTools tools = new EditorTools();
        GreyboxTools.Register(tools);
        return tools;
    }

    /// <summary>What Greybox adds, in the order added, its right-click menu grouped by heading.</summary>
    public IReadOnlyList<AddEntry> Entries
    {
        get { return _entries; }
    }

    public void Add(AddEntry entry)
    {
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
    public AddEntry? FindByKey(ViewportKey key)
    {
        for (int index = 0; index < _entries.Count; index++)
        {
            AddEntry entry = _entries[index];
            if (entry.Key is not null && entry.Key.Value == key)
            {
                return entry;
            }
        }

        return null;
    }
}
