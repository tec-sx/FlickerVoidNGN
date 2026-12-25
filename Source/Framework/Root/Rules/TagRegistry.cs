using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Rules;

/// <summary>
/// The tree of tags. A tag keeps the number it was declared with for the whole run; the tree is laid out in order once the
/// declarations are done (<see cref="Seal"/>, or the first question after a new declaration), so that everything under a tag is one
/// run of positions and asking whether one tag is under another is two comparisons.
/// </summary>
public sealed class TagRegistry
{
    private readonly ResourceManager? _resources;
    private readonly Dictionary<string, Tag> _byName = new Dictionary<string, Tag>(StringComparer.Ordinal);
    private readonly Dictionary<string, Tag>.AlternateLookup<ReadOnlySpan<char>> _byChars;
    private string[] _names = new string[64];
    private int[] _parent = new int[64];
    private int _count = 1;
    private int[] _position = new int[64];
    private int[] _end = new int[64];
    private int[] _childStart = new int[64];
    private int[] _childCount = new int[64];
    private Tag[] _children = new Tag[64];
    private int _rootCount;
    private bool _laidOut;
    private readonly NameOrder _order;

    public TagRegistry()
    {
        _byChars = _byName.GetAlternateLookup<ReadOnlySpan<char>>();
        _names[0] = string.Empty;
        _order = new NameOrder(this);
    }

    /// <summary>A registry that loads tag files through <paramref name="resources"/>.</summary>
    public TagRegistry(ResourceManager resources)
        : this()
    {
        _resources = resources;
    }

    /// <summary>Tags declared, not counting <see cref="Tag.None"/>.</summary>
    public int Count
    {
        get
        {
            return _count - 1;
        }
    }

    /// <summary>Every declared tag's name, in the order they were declared.</summary>
    public ReadOnlySpan<string> Names
    {
        get
        {
            return new ReadOnlySpan<string>(_names, 1, _count - 1);
        }
    }

    /// <summary>The project's declared tags, a <c>.sltags</c> file: <c>{ "tags": [ "Kind.Resident", ... ] }</c>.</summary>
    public void Load(string path)
    {
        if (_resources == null)
        {
            throw new InvalidOperationException("This tag registry was made without a resource manager.");
        }

        string json = _resources.ReadText(path);
        try
        {
            Read(json);
        }
        catch (Exception exception)
        {
            throw new ResourceException(path, path + ": " + exception.Message, exception);
        }
    }

    /// <summary>Declares every tag a tags file's text names.</summary>
    public void Read(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json, JsonFiles.DocumentOptions);
        FieldReader fields = FieldReader.ForRule(document.RootElement, "the file");
        List<string> names = new List<string>();
        fields.Texts("tags"u8, names);
        fields.TellUnread();
        for (int i = 0; i < names.Count; i++)
        {
            Declare(names[i]);
        }
    }

    /// <summary>Whether the text can name a tag: words joined by single dots.</summary>
    public static bool IsName(string name)
    {
        return name.Length > 0 && name[0] != '.' && name[name.Length - 1] != '.' && !name.Contains("..", StringComparison.Ordinal);
    }

    /// <summary>The tag of this name, declared with every tag above it if it was not yet; a kit declares the branches it reads.</summary>
    public Tag Declare(string name)
    {
        Tag known;
        if (_byName.TryGetValue(name, out known))
        {
            return known;
        }

        if (!IsName(name))
        {
            throw new ArgumentException("'" + name + "' is not a tag name: words joined by single dots.", nameof(name));
        }

        int parent = 0;
        int dot = name.LastIndexOf('.');
        if (dot > 0)
        {
            string parentName = name.Substring(0, dot);
            parent = Declare(parentName).Index;
        }

        int index = _count;
        if (index == _names.Length)
        {
            Grow();
        }

        _names[index] = name;
        _parent[index] = parent;
        _count++;
        Tag tag = new Tag(index);
        _byName.Add(name, tag);
        _laidOut = false;
        return tag;
    }

    /// <summary>Throws when the tag was never declared.</summary>
    public Tag Get(string name)
    {
        Tag tag;
        if (!_byName.TryGetValue(name, out tag))
        {
            throw new KeyNotFoundException("The tag '" + name + "' was never declared.");
        }

        return tag;
    }

    public bool TryGet(string name, out Tag tag)
    {
        return _byName.TryGetValue(name, out tag);
    }

    /// <summary>The tag of a name held as characters, such as one copied out of a file, found without making a string.</summary>
    public bool TryGet(ReadOnlySpan<char> name, out Tag tag)
    {
        return _byChars.TryGetValue(name, out tag);
    }

    public string GetName(Tag tag)
    {
        return _names[tag.Index];
    }

    /// <summary>True when <paramref name="tag"/> is <paramref name="ancestor"/> or under it; false when either is none.</summary>
    public bool IsA(Tag tag, Tag ancestor)
    {
        if (tag.IsNone || ancestor.IsNone)
        {
            return false;
        }

        if (!_laidOut)
        {
            LayOut();
        }

        int position = _position[tag.Index];
        return position >= _position[ancestor.Index] && position < _end[ancestor.Index];
    }

    public Tag GetParent(Tag tag)
    {
        return new Tag(_parent[tag.Index]);
    }

    /// <summary>The tags right under this one, by name; under <see cref="Tag.None"/>, the roots.</summary>
    public ReadOnlySpan<Tag> GetChildren(Tag tag)
    {
        if (!_laidOut)
        {
            LayOut();
        }

        if (tag.IsNone)
        {
            return new ReadOnlySpan<Tag>(_children, 0, _rootCount);
        }

        return new ReadOnlySpan<Tag>(_children, _childStart[tag.Index], _childCount[tag.Index]);
    }

    /// <summary>After the kits declared their tags: lays the tree out, so the first question in a frame does not.</summary>
    public void Seal()
    {
        if (!_laidOut)
        {
            LayOut();
        }
    }

    // Children are kept side by side, roots first, then each tag's children after its own place in tree order; positions are given
    // walking the tree, so a tag's subtree is the run from its position to its end.
    private void LayOut()
    {
        int count = _count;
        if (_position.Length < _names.Length)
        {
            Array.Resize(ref _position, _names.Length);
            Array.Resize(ref _end, _names.Length);
            Array.Resize(ref _childStart, _names.Length);
            Array.Resize(ref _childCount, _names.Length);
            Array.Resize(ref _children, _names.Length);
        }

        Array.Clear(_childCount, 0, count);
        for (int i = 1; i < count; i++)
        {
            _childCount[_parent[i]]++;
        }

        _rootCount = _childCount[0];
        int next = 0;
        for (int i = 0; i < count; i++)
        {
            _childStart[i] = next;
            next += _childCount[i];
        }

        Array.Clear(_childCount, 0, count);
        for (int i = 1; i < count; i++)
        {
            int parent = _parent[i];
            _children[_childStart[parent] + _childCount[parent]] = new Tag(i);
            _childCount[parent]++;
        }

        for (int i = 0; i < count; i++)
        {
            Array.Sort(_children, _childStart[i], _childCount[i], _order);
        }

        int position = 0;
        for (int i = 0; i < _rootCount; i++)
        {
            position = Place(_children[_childStart[0] + i].Index, position);
        }

        _laidOut = true;
    }

    private int Place(int tag, int position)
    {
        _position[tag] = position;
        position++;
        int start = _childStart[tag];
        int children = _childCount[tag];
        for (int i = 0; i < children; i++)
        {
            position = Place(_children[start + i].Index, position);
        }

        _end[tag] = position;
        return position;
    }

    private void Grow()
    {
        int size = _names.Length * 2;
        Array.Resize(ref _names, size);
        Array.Resize(ref _parent, size);
    }

    private sealed class NameOrder : IComparer<Tag>
    {
        private readonly TagRegistry _tags;

        public NameOrder(TagRegistry tags)
        {
            _tags = tags;
        }

        public int Compare(Tag x, Tag y)
        {
            return string.CompareOrdinal(_tags.GetName(x), _tags.GetName(y));
        }
    }
}
