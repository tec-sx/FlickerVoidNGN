namespace Straylight.Editor.Core.Input;

/// <summary>One action a key starts, under its tool's section: its id for the file, its name for people, its default and its key now.</summary>
public sealed class KeyBinding
{
    private readonly string _id;
    private readonly string _section;
    private readonly string _name;
    private readonly KeyChord _default;

    public KeyBinding(string id, string section, string name, KeyChord defaultChord)
    {
        _id = id;
        _section = section;
        _name = name;
        _default = defaultChord;
        Chord = defaultChord;
    }

    /// <summary>The binding's id, kept in the layout file: the section and the action, "Mesh.Extrude".</summary>
    public string Id
    {
        get { return _id; }
    }

    /// <summary>The tool or extension the binding belongs to, its section on the settings page.</summary>
    public string Section
    {
        get { return _section; }
    }

    public string Name
    {
        get { return _name; }
    }

    public KeyChord Default
    {
        get { return _default; }
    }

    /// <summary>The key the action answers to now.</summary>
    public KeyChord Chord { get; set; }

    public bool IsDefault
    {
        get { return Chord.SameAs(_default); }
    }

    /// <summary>The key as the menus and the rail's tips show it, or null for none.</summary>
    public string? Gesture
    {
        get
        {
            if (!Chord.HasKey)
            {
                return null;
            }

            return Chord.ToString();
        }
    }
}
