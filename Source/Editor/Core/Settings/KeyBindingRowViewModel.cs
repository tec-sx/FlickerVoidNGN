using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;

namespace Straylight.Editor.Core.Settings;

/// <summary>One key binding on the settings page: a click on its key listens for the next key pressed, which becomes the binding.</summary>
public sealed partial class KeyBindingRowViewModel : ObservableObject, ISettingsRow
{
    private readonly KeyBindings _bindings;
    private readonly KeyBinding _binding;

    public KeyBindingRowViewModel(KeyBindings bindings, KeyBinding binding)
    {
        _bindings = bindings;
        _binding = binding;
    }

    public KeyBinding Binding
    {
        get { return _binding; }
    }

    public string Label
    {
        get { return _binding.Name; }
    }

    /// <summary>The key as the button shows it: the binding's key, "Press a key" while listening, "None" for no key.</summary>
    public string KeyText
    {
        get
        {
            if (IsListening)
            {
                return "Press a key";
            }

            if (!_binding.Chord.HasKey)
            {
                return "None";
            }

            return _binding.Chord.ToString();
        }
    }

    /// <summary>The binding of the same section on the same key, which the viewport would start instead; empty when none.</summary>
    public string Clash
    {
        get
        {
            KeyBinding? other = _bindings.FindClash(_binding);
            if (other is null)
            {
                return string.Empty;
            }

            return "Also " + other.Name;
        }
    }

    public bool HasClash
    {
        get { return Clash.Length > 0; }
    }

    public bool IsChanged
    {
        get { return !_binding.IsDefault; }
    }

    /// <summary>The binding's id and default, for the row's tip.</summary>
    public string Help
    {
        get
        {
            string text = _binding.Default.ToString();
            if (text.Length == 0)
            {
                text = "no key";
            }

            return _binding.Id + ", " + text + " by default";
        }
    }

    /// <summary>Whether the next key pressed becomes the binding.</summary>
    [ObservableProperty]
    public partial bool IsListening { get; private set; }

    /// <summary>Listens for the next key, or stops listening.</summary>
    [RelayCommand]
    public void Listen()
    {
        IsListening = !IsListening;
        OnPropertyChanged(nameof(KeyText));
    }

    /// <summary>The key pressed while listening: Escape keeps the binding, any other key becomes it. True when taken.</summary>
    public bool Take(ViewportKey key, ChordModifiers modifiers)
    {
        if (!IsListening)
        {
            return false;
        }

        IsListening = false;
        if (key != ViewportKey.Escape)
        {
            KeyChord chord = new KeyChord(key, modifiers);
            _bindings.Set(_binding, chord);
        }

        Refresh();
        return true;
    }

    /// <summary>Takes the key off the binding.</summary>
    [RelayCommand]
    public void Clear()
    {
        IsListening = false;
        _bindings.Set(_binding, KeyChord.None);
        Refresh();
    }

    /// <summary>Puts the binding's default key back.</summary>
    [RelayCommand]
    public void Reset()
    {
        IsListening = false;
        _bindings.Set(_binding, _binding.Default);
        Refresh();
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(KeyText));
        OnPropertyChanged(nameof(Clash));
        OnPropertyChanged(nameof(HasClash));
        OnPropertyChanged(nameof(IsChanged));
    }
}
