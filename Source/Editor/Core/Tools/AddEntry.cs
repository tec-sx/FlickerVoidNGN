using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Scenes;

namespace Straylight.Editor.Core.Tools;

/// <summary>
/// One thing a tool adds to the scene in Greybox: the entity it makes, the heading of the right-click menu it is listed under, the
/// key that adds it, if any, and whether the tool rail shows it.
/// </summary>
public sealed class AddEntry
{
    private readonly EntityPreset _preset;
    private readonly string _heading;
    private readonly ViewportKey? _key;
    private readonly bool _onRail;

    public AddEntry(EntityPreset preset, string heading, ViewportKey? key, bool onRail)
    {
        _preset = preset;
        _heading = heading;
        _key = key;
        _onRail = onRail;
    }

    public EntityPreset Preset
    {
        get { return _preset; }
    }

    public string Name
    {
        get { return _preset.Name; }
    }

    /// <summary>The icon's name in the shell's icon set.</summary>
    public string? Icon
    {
        get { return _preset.Icon; }
    }

    public string Heading
    {
        get { return _heading; }
    }

    public ViewportKey? Key
    {
        get { return _key; }
    }

    /// <summary>The key as the menus and the rail's tip show it, or null for none.</summary>
    public string? Gesture
    {
        get
        {
            if (_key is null)
            {
                return null;
            }

            ViewportKey key = _key.Value;
            return key.ToString();
        }
    }

    public bool OnRail
    {
        get { return _onRail; }
    }
}
