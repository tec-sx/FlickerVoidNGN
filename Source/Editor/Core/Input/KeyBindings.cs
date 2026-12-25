using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;

namespace Straylight.Editor.Core.Input;

/// <summary>
/// The editor's key bindings, in sections by tool, in the order the tools added them: the viewport asks which action of a section
/// a key starts, and the settings page changes them. Only the bindings changed from their defaults are kept in the layout file.
/// </summary>
public sealed class KeyBindings
{
    private readonly List<KeyBinding> _bindings = new List<KeyBinding>();
    private readonly List<string> _sections = new List<string>();
    private readonly Dictionary<string, KeyBinding> _byId = new Dictionary<string, KeyBinding>(StringComparer.Ordinal);

    /// <summary>Raised after a binding's key changed.</summary>
    public event Action? Changed;

    /// <summary>The sections in the order their first binding was added.</summary>
    public IReadOnlyList<string> Sections
    {
        get { return _sections; }
    }

    /// <summary>Adds a binding, or gives back the one already added under the id.</summary>
    public KeyBinding Add(string section, string action, string name, KeyChord defaultChord)
    {
        string id = section + "." + action;
        KeyBinding? found;
        if (_byId.TryGetValue(id, out found))
        {
            return found;
        }

        KeyBinding binding = new KeyBinding(id, section, name, defaultChord);
        _bindings.Add(binding);
        _byId.Add(id, binding);
        if (!_sections.Contains(section))
        {
            _sections.Add(section);
        }

        return binding;
    }

    public KeyBinding? Get(string id)
    {
        KeyBinding? found;
        _byId.TryGetValue(id, out found);
        return found;
    }

    /// <summary>The section's bindings, in the order added.</summary>
    public List<KeyBinding> GetSection(string section)
    {
        List<KeyBinding> found = new List<KeyBinding>();
        for (int index = 0; index < _bindings.Count; index++)
        {
            if (_bindings[index].Section == section)
            {
                found.Add(_bindings[index]);
            }
        }

        return found;
    }

    /// <summary>The action of the section the key starts, or null.</summary>
    public KeyBinding? Find(string section, ViewportKey key, ChordModifiers modifiers)
    {
        for (int index = 0; index < _bindings.Count; index++)
        {
            KeyBinding binding = _bindings[index];
            if (binding.Section == section && binding.Chord.Matches(key, modifiers))
            {
                return binding;
            }
        }

        return null;
    }

    /// <summary>Whether the action with the id is the one of its section the key starts.</summary>
    public bool Is(string id, ViewportKey key, ChordModifiers modifiers)
    {
        KeyBinding? binding = Get(id);
        if (binding is null)
        {
            return false;
        }

        return binding.Chord.Matches(key, modifiers);
    }

    /// <summary>Another binding of the same section on the same key, which would take it first; null when none.</summary>
    public KeyBinding? FindClash(KeyBinding binding)
    {
        if (!binding.Chord.HasKey)
        {
            return null;
        }

        for (int index = 0; index < _bindings.Count; index++)
        {
            KeyBinding other = _bindings[index];
            if (other != binding && other.Section == binding.Section && other.Chord.SameAs(binding.Chord))
            {
                return other;
            }
        }

        return null;
    }

    public void Set(KeyBinding binding, KeyChord chord)
    {
        if (binding.Chord.SameAs(chord))
        {
            return;
        }

        binding.Chord = chord;
        Changed?.Invoke();
    }

    /// <summary>Puts every binding back to its default.</summary>
    public void ResetAll()
    {
        bool changed = false;
        for (int index = 0; index < _bindings.Count; index++)
        {
            KeyBinding binding = _bindings[index];
            if (!binding.IsDefault)
            {
                binding.Chord = binding.Default;
                changed = true;
            }
        }

        if (changed)
        {
            Changed?.Invoke();
        }
    }

    /// <summary>The bindings changed from their defaults, by id, as the layout file keeps them.</summary>
    public Dictionary<string, string> WriteChanges()
    {
        Dictionary<string, string> changes = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int index = 0; index < _bindings.Count; index++)
        {
            KeyBinding binding = _bindings[index];
            if (!binding.IsDefault)
            {
                changes.Add(binding.Id, binding.Chord.ToString());
            }
        }

        return changes;
    }

    /// <summary>Sets the bindings the layout file changed; ids no tool added and keys that can't be read are left out.</summary>
    public void ReadChanges(IReadOnlyDictionary<string, string> changes)
    {
        bool changed = false;
        foreach (KeyValuePair<string, string> change in changes)
        {
            KeyBinding? binding = Get(change.Key);
            KeyChord chord;
            if (binding is null || !KeyChord.TryParse(change.Value, out chord))
            {
                continue;
            }

            binding.Chord = chord;
            changed = true;
        }

        if (changed)
        {
            Changed?.Invoke();
        }
    }
}
