using System;
using System.Globalization;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Framework.UI.Menus;

/// <summary>
/// A row that shows and sets one of the Engine's variables: a switch for a true or false, a choice for an enum's names or for the
/// values offered for a text, an amount between a least and a most for a number. It sets the variable as it changes, and reads it
/// back on <see cref="Refresh"/>, which its content calls each frame while it shows.
/// </summary>
public sealed partial class SettingRow : ViewModel
{
    public readonly ConfigVariable Variable;
    public readonly LocalizedText Name;
    public readonly LocalizedText About;

    /// <summary>The least, the most and the step of <see cref="Value"/>; an amount's are the kit's to set.</summary>
    public float Minimum;
    public float Maximum = 1;
    public float Step = 1;

    private readonly SettingKindType _kind;
    private string[] _values;
    private LocalizedText[] _names;
    private string? _read;
    private LocalizedText _valueText;
    private bool _isOn;
    private float _amount;
    private int _choice;
    private bool _isDefault;

    public SettingRow(ConfigVariable variable, LocalizedText name, LocalizedText about)
    {
        Variable = variable;
        Name = name;
        About = about;
        _kind = ToKind(variable.Kind);
        _values = variable.Choices;
        _names = Array.Empty<LocalizedText>();
        if (_kind == SettingKindType.Choice)
        {
            Maximum = Math.Max(0, _values.Length - 1);
        }
        else if (variable.Kind == ConfigValueKind.Integer)
        {
            Maximum = 10;
        }
        else if (_kind == SettingKindType.Amount)
        {
            Step = 0.1f;
        }

        Read();
    }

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

    /// <summary>What a slider shows of any of them and sets: a switch's 0 or 1, the place of a choice, an amount.</summary>
    public float Value
    {
        get
        {
            switch (_kind)
            {
                case SettingKindType.Switch:
                    if (_isOn)
                    {
                        return 1;
                    }

                    return 0;
                case SettingKindType.Choice:
                    return Math.Max(0, _choice);
                default:
                    return _amount;
            }
        }
        set
        {
            switch (_kind)
            {
                case SettingKindType.Switch:
                    IsOn = value >= 0.5f;
                    break;
                case SettingKindType.Choice:
                    Choice = (int)MathF.Round(value);
                    break;
                default:
                    Amount = value;
                    break;
            }
        }
    }

    /// <summary>A switch's value; set, it sets the variable.</summary>
    public bool IsOn
    {
        get
        {
            return _isOn;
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

    /// <summary>The place of a choice's value among those it has; -1 when the value is none of them.</summary>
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

    /// <summary>How many values a choice has.</summary>
    public int ChoiceCount
    {
        get
        {
            return _values.Length;
        }
    }

    /// <summary>The value as the row shows it: a choice by its name, an amount as a number.</summary>
    public LocalizedText ValueText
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
            return _isDefault;
        }
    }

    /// <summary>Names a choice's values in the order of the variable's choices, for the player to read in place of the names in code.</summary>
    public void NameChoices(LocalizedText[] names)
    {
        _names = names;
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
        Maximum = Math.Max(0, values.Length - 1);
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

    /// <summary>Reads the variable back if it was changed elsewhere.</summary>
    public void Refresh()
    {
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
                IsOn = !_isOn;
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

    private void Read()
    {
        _read = Variable.Text;
        _isDefault = Variable.IsDefault;
        string value = _read;
        switch (_kind)
        {
            case SettingKindType.Switch:
                _isOn = Variable.Boolean;
                break;
            case SettingKindType.Choice:
                _choice = FindChoice();
                if (_choice >= 0)
                {
                    value = _values[_choice];
                }

                break;
            default:
                _amount = Variable.Number;
                if (Variable.Kind == ConfigValueKind.Integer)
                {
                    _amount = Variable.Integer;
                }

                value = _amount.ToString("0.##", CultureInfo.InvariantCulture);
                break;
        }

        _valueText = new LocalizedText(string.Empty, value, null);
        if (_kind == SettingKindType.Choice && _choice >= 0 && _choice < _names.Length)
        {
            _valueText = _names[_choice];
        }

        Changed();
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
