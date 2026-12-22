using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Menus;

/// <summary>
/// A row that shows and sets one of the Engine's variables: a switch for a true or false, a choice for an enum's names or for the
/// values offered for a text, an amount between a least and a most for a number. It sets the variable as it changes, and reads it
/// back, and its texts in the chosen language, on <see cref="Refresh"/>, which its content calls each frame while it shows.
/// </summary>
public sealed class SettingRow : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs NameChanged = new PropertyChangedEventArgs(nameof(NameText));
    private static readonly PropertyChangedEventArgs AboutChanged = new PropertyChangedEventArgs(nameof(AboutText));
    private static readonly PropertyChangedEventArgs OnChanged = new PropertyChangedEventArgs(nameof(IsOn));
    private static readonly PropertyChangedEventArgs AmountChanged = new PropertyChangedEventArgs(nameof(Amount));
    private static readonly PropertyChangedEventArgs ChoiceChanged = new PropertyChangedEventArgs(nameof(Choice));
    private static readonly PropertyChangedEventArgs ChoicesChanged = new PropertyChangedEventArgs(nameof(Choices));
    private static readonly PropertyChangedEventArgs ValueChanged = new PropertyChangedEventArgs(nameof(ValueText));
    private static readonly PropertyChangedEventArgs DefaultChanged = new PropertyChangedEventArgs(nameof(IsDefault));

    public readonly ConfigVariable Variable;
    public readonly LocalizedText Name;
    public readonly LocalizedText About;

    /// <summary>An amount's least, most and step; a whole number's are rounded.</summary>
    public float Minimum;
    public float Maximum = 1;
    public float Step = 0.1f;

    public readonly UICommand ResetCommand;
    public readonly UICommand IncreaseCommand;
    public readonly UICommand DecreaseCommand;

    private readonly TextManager _texts;
    private readonly SettingKindType _kind;
    private readonly List<string> _choices = new List<string>();
    private string[] _values;
    private LocalizedText[] _names;
    private string _culture = string.Empty;
    private string _read = string.Empty;
    private string _nameText = string.Empty;
    private string _aboutText = string.Empty;
    private string _valueText = string.Empty;
    private bool _on;
    private float _amount;
    private int _choice;
    private bool _default;

    public SettingRow(ConfigVariable variable, LocalizedText name, LocalizedText about, TextManager texts)
    {
        Variable = variable;
        Name = name;
        About = about;
        _texts = texts;
        _kind = ToKind(variable.Kind);
        _values = variable.Choices;
        _names = Array.Empty<LocalizedText>();
        if (variable.Kind == ConfigValueKind.Integer)
        {
            Maximum = 10;
            Step = 1;
        }

        ResetCommand = new UICommand(Reset);
        IncreaseCommand = new UICommand(Increase);
        DecreaseCommand = new UICommand(Decrease);
        Localize();
        Read();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public SettingKindType Kind
    {
        get
        {
            return _kind;
        }
    }

    public bool IsSwitch
    {
        get
        {
            return _kind == SettingKindType.Switch;
        }
    }

    public bool IsChoice
    {
        get
        {
            return _kind == SettingKindType.Choice;
        }
    }

    public bool IsAmount
    {
        get
        {
            return _kind == SettingKindType.Amount;
        }
    }

    public string NameText
    {
        get
        {
            return _nameText;
        }
    }

    public string AboutText
    {
        get
        {
            return _aboutText;
        }
    }

    /// <summary>A switch's value; set, it sets the variable.</summary>
    public bool IsOn
    {
        get
        {
            return _on;
        }
        set
        {
            if (_kind == SettingKindType.Switch)
            {
                Variable.Set(value);
                Read();
            }
        }
    }

    /// <summary>An amount's value; set, it is held between the least and the most, whichever is the smaller, and sets the variable; what is no number is refused.</summary>
    public float Amount
    {
        get
        {
            return _amount;
        }
        set
        {
            if (_kind != SettingKindType.Amount || !float.IsFinite(value))
            {
                return;
            }

            float least = MathF.Min(Minimum, Maximum);
            float most = MathF.Max(Minimum, Maximum);
            float held = Math.Clamp(value, least, most);
            if (Variable.Kind == ConfigValueKind.Integer)
            {
                int whole = (int)MathF.Round(held);
                Variable.Set(whole);
            }
            else
            {
                Variable.Set(held);
            }

            Read();
        }
    }

    /// <summary>The place of a choice's value among <see cref="Choices"/>; -1 when the value is none of them.</summary>
    public int Choice
    {
        get
        {
            return _choice;
        }
        set
        {
            if (_kind != SettingKindType.Choice || value < 0 || value >= _values.Length)
            {
                return;
            }

            if (Variable.Kind == ConfigValueKind.Text)
            {
                Variable.Set(_values[value]);
            }
            else
            {
                Variable.TrySet(_values[value]);
            }

            Read();
        }
    }

    /// <summary>A choice's values as the player reads them.</summary>
    public IReadOnlyList<string> Choices
    {
        get
        {
            return _choices;
        }
    }

    /// <summary>The value as the row shows it: a choice by its name, an amount as a number.</summary>
    public string ValueText
    {
        get
        {
            return _valueText;
        }
    }

    public bool IsDefault
    {
        get
        {
            return _default;
        }
    }

    /// <summary>Names a choice's values in the order of the variable's choices, for the player to read in place of the names in code.</summary>
    public void NameChoices(LocalizedText[] names)
    {
        _names = names;
        Localize();
        Read();
    }

    /// <summary>Makes a text variable a choice of these values, read by the names, such as the languages there are.</summary>
    public void Offer(string[] values, LocalizedText[] names)
    {
        if (Variable.Kind != ConfigValueKind.Text)
        {
            throw new InvalidOperationException(Variable.Name + " is not a text: its choices are its own.");
        }

        if (values.Length != names.Length)
        {
            throw new ArgumentException("Each value offered has a name.", nameof(names));
        }

        _values = values;
        _names = names;
        Localize();
        Read();
    }

    /// <summary>The next value: a switch turned, the next choice round, an amount a step more.</summary>
    public void Increase()
    {
        Move(1);
    }

    /// <summary>The value before: a switch turned, the choice before round, an amount a step less.</summary>
    public void Decrease()
    {
        Move(-1);
    }

    /// <summary>Puts the variable's default back.</summary>
    public void Reset()
    {
        Variable.Reset();
        Read();
    }

    /// <summary>Reads the variable back if it was changed elsewhere, and the texts if the language changed.</summary>
    public void Refresh()
    {
        if (!ReferenceEquals(_texts.Culture, _culture))
        {
            Localize();
        }

        if (!ReferenceEquals(Variable.Text, _read))
        {
            Read();
        }
    }

    private void Move(int direction)
    {
        switch (_kind)
        {
            case SettingKindType.Switch:
                IsOn = !_on;
                break;
            case SettingKindType.Choice:
                if (_values.Length > 0)
                {
                    int from = Math.Max(_choice, 0);
                    int next = (((from + direction) % _values.Length) + _values.Length) % _values.Length;
                    Choice = next;
                }

                break;
            default:
                Amount = _amount + (direction * Step);
                break;
        }
    }

    private void Localize()
    {
        _culture = _texts.Culture;
        string name = Say(in Name);
        string about = Say(in About);
        Tell(ref _nameText, name, NameChanged);
        Tell(ref _aboutText, about, AboutChanged);
        _choices.Clear();
        for (int i = 0; i < _values.Length; i++)
        {
            string text = _values[i];
            if (i < _names.Length)
            {
                text = Say(in _names[i]);
            }

            _choices.Add(text);
        }

        PropertyChanged?.Invoke(this, ChoicesChanged);
        _read = string.Empty;
        Read();
    }

    private void Read()
    {
        _read = Variable.Text;
        bool isDefault = Variable.IsDefault;
        if (isDefault != _default)
        {
            _default = isDefault;
            PropertyChanged?.Invoke(this, DefaultChanged);
        }

        string value;
        switch (_kind)
        {
            case SettingKindType.Switch:
                bool on = Variable.Boolean;
                if (on != _on)
                {
                    _on = on;
                    PropertyChanged?.Invoke(this, OnChanged);
                }

                value = _read;
                break;
            case SettingKindType.Choice:
                int choice = FindChoice();
                if (choice != _choice)
                {
                    _choice = choice;
                    PropertyChanged?.Invoke(this, ChoiceChanged);
                }

                value = _read;
                if (choice >= 0)
                {
                    value = _choices[choice];
                }

                break;
            default:
                float amount = Variable.Number;
                if (Variable.Kind == ConfigValueKind.Integer)
                {
                    amount = Variable.Integer;
                }

                if (amount != _amount)
                {
                    _amount = amount;
                    PropertyChanged?.Invoke(this, AmountChanged);
                }

                value = amount.ToString("0.##", CultureInfo.InvariantCulture);
                break;
        }

        Tell(ref _valueText, value, ValueChanged);
    }

    private int FindChoice()
    {
        string read = Variable.Text;
        for (int i = 0; i < _values.Length; i++)
        {
            if (string.Equals(_values[i], read, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private string Say(in LocalizedText text)
    {
        if (text.IsEmpty)
        {
            return string.Empty;
        }

        return _texts.Get(in text);
    }

    private void Tell(ref string field, string value, PropertyChangedEventArgs changed)
    {
        if (string.Equals(field, value, StringComparison.Ordinal))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, changed);
    }

    private static SettingKindType ToKind(ConfigValueKind kind)
    {
        switch (kind)
        {
            case ConfigValueKind.Boolean:
                return SettingKindType.Switch;
            case ConfigValueKind.Choice:
            case ConfigValueKind.Text:
                return SettingKindType.Choice;
            default:
                return SettingKindType.Amount;
        }
    }
}
