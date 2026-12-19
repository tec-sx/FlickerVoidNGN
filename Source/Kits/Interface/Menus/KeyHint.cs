using System.ComponentModel;

namespace Straylight.Kits.Interface.Menus;

/// <summary>A key hint: the key caps of an action and what it does.</summary>
public sealed class KeyHint : Model
{
    private static readonly PropertyChangedEventArgs KeysChanged = new PropertyChangedEventArgs(nameof(Keys));
    private static readonly PropertyChangedEventArgs LabelChanged = new PropertyChangedEventArgs(nameof(Label));

    private string[] _keys = System.Array.Empty<string>();
    private string _key = string.Empty;
    private string _label = string.Empty;

    public string[] Keys
    {
        get
        {
            return _keys;
        }
    }

    public string Label
    {
        get
        {
            return _label;
        }
    }

    /// <summary>Shows one key cap and the label; a key left empty shows none.</summary>
    public void Show(string key, string label)
    {
        if (!string.Equals(_key, key, System.StringComparison.Ordinal))
        {
            _key = key;
            if (key.Length == 0)
            {
                _keys = System.Array.Empty<string>();
            }
            else
            {
                _keys = new string[] { key };
            }

            Notify(KeysChanged);
        }

        Set(ref _label, label, LabelChanged);
    }

    /// <summary>Shows a key cap for each key, and the label.</summary>
    public void Show(string[] keys, string label)
    {
        _key = string.Join(" ", keys);
        _keys = keys;
        Notify(KeysChanged);
        Set(ref _label, label, LabelChanged);
    }
}
