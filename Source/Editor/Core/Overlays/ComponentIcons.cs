using System;
using System.Collections.Generic;

namespace Straylight.Editor.Core.Overlays;

/// <summary>
/// The viewport icon each component kind names for an entity it is on: an entity the game draws nothing for shows its first component's
/// that names one, before the icons of carriers such as a trigger or a volume, which take their meaning from the components on them; a
/// kind named always, such as a light, shows its icon on a drawn entity too, so a light in a lamp can be clicked.
/// </summary>
public sealed class ComponentIcons
{
    private readonly Dictionary<string, EditorIcon> _icons = new Dictionary<string, EditorIcon>(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _ranks = new Dictionary<string, int>(StringComparer.Ordinal);
    private readonly HashSet<string> _always = new HashSet<string>(StringComparer.Ordinal);
    private int _fallbacks;

    public ComponentIcons()
    {
        Add("pointLight", EditorIcon.PointLight, true);
        Add("spotLight", EditorIcon.SpotLight, true);
        Add("camera", EditorIcon.Camera, false);
        Add("probes", EditorIcon.IrradianceVolume, false);
        Add("fog", EditorIcon.Fog, false);
        Add("indoor", EditorIcon.Indoor, false);
        Add("cameraCue", EditorIcon.CameraCue, false);
        Add("decal", EditorIcon.Decal, false);
        AddFallback("trigger", EditorIcon.Trigger);
        AddFallback("volume", EditorIcon.Volume);
    }

    /// <summary>Names the kind's icon; with <paramref name="always"/> it shows on drawn entities too.</summary>
    public void Add(string kind, EditorIcon icon, bool always)
    {
        _icons[kind] = icon;
        _ranks[kind] = 0;
        if (always)
        {
            _always.Add(kind);
        }
        else
        {
            _always.Remove(kind);
        }
    }

    /// <summary>Names a carrier's icon, shown only when no other component names one; carriers named earlier come first.</summary>
    public void AddFallback(string kind, EditorIcon icon)
    {
        _fallbacks++;
        _icons[kind] = icon;
        _ranks[kind] = _fallbacks;
        _always.Remove(kind);
    }

    /// <summary>The kind's icon and its rank, 0 for a kind's own and higher for carriers, which give way to lower ranks.</summary>
    public bool TryGet(string kind, out EditorIcon icon, out int rank)
    {
        rank = 0;
        if (!_icons.TryGetValue(kind, out icon))
        {
            return false;
        }

        rank = _ranks[kind];
        return true;
    }

    public bool IsAlways(string kind)
    {
        return _always.Contains(kind);
    }
}
