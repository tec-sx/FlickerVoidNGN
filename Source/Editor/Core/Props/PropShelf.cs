using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tools;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;

namespace Straylight.Editor.Core.Props;

/// <summary>The props a game has, each an entry of Greybox's Add menu with its picture, drawn when the menu first shows it and again when its file changes.</summary>
public sealed class PropShelf
{
    private readonly List<AddEntry> _entries = new List<AddEntry>();
    private readonly Dictionary<string, uint[]?> _pictures = new Dictionary<string, uint[]?>(StringComparer.Ordinal);
    private Straylight.Framework.Game? _game;
    private int _version;

    /// <summary>One for each <c>.slprop</c> of the game's content, by name; none for a game without the Props extension.</summary>
    public IReadOnlyList<AddEntry> Find(Straylight.Framework.Game game)
    {
        PropsExtension? extension;
        if (!game.Modules.TryGet(out extension))
        {
            _entries.Clear();
            return _entries;
        }

        PropLibrary library = extension!.Library;
        if (_game != game || _version != library.Version)
        {
            _game = game;
            _version = library.Version;
            _pictures.Clear();
        }

        _entries.Clear();
        string[] paths = game.Engine.Resources.List(string.Empty, "*" + PropFile.Extension);
        Array.Sort(paths, ComparePaths);
        for (int i = 0; i < paths.Length; i++)
        {
            string path = paths[i].Replace('\\', '/');
            AddEntry entry = MakeEntry(path);
            _entries.Add(entry);
        }

        return _entries;
    }

    /// <summary>The picture of the prop an entry adds, as a tile's pixels; null for one whose file can't be read.</summary>
    public uint[]? FindPicture(AddEntry entry)
    {
        string path = entry.Preset.Values[PropTools.RowKind + ".file"];
        uint[]? picture;
        if (_game is null || _pictures.TryGetValue(path, out picture))
        {
            return _pictures.GetValueOrDefault(path);
        }

        PropsExtension extension = _game.Modules.Get<PropsExtension>();
        PropFile? file = extension.Library.Find(path);
        if (file is not null)
        {
            picture = PropPicture.Draw(file, _game.Engine.Resources);
        }

        _pictures.Add(path, picture);
        return picture;
    }

    private static AddEntry MakeEntry(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        List<string> components = new List<string>();
        components.Add("transform");
        components.Add(PropTools.RowKind);
        Dictionary<string, string> values = new Dictionary<string, string>();
        string quoted = JsonEncodedText.Encode(path).ToString();
        values.Add(PropTools.RowKind, "{ \"file\": \"" + quoted + "\" }");
        values.Add(PropTools.RowKind + ".file", path);
        EntityPreset preset = new EntityPreset(name, components, PropTools.Heading) { Icon = "Prop", Values = values };
        return new AddEntry(preset, PropTools.Heading, null, false);
    }

    // By name; of two of one name the game's own comes first.
    private static int ComparePaths(string one, string other)
    {
        string name = Path.GetFileName(one);
        string otherName = Path.GetFileName(other);
        int order = string.Compare(name, otherName, StringComparison.OrdinalIgnoreCase);
        if (order == 0)
        {
            order = one.Length.CompareTo(other.Length);
        }

        return order;
    }
}
