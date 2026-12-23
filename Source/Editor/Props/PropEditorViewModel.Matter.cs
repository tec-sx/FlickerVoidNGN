using System;
using System.Collections.Generic;

using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Props.Matter;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Props;

/// <summary>What the prop is made of and what follows: its weight, whether it stands or lies loose, and how it breaks and burns.</summary>
public sealed partial class PropEditorViewModel
{
    private const float KnockedLoose = 3;
    private const float BreaksAt = 5;

    private static readonly string[] HandleNames = new string[] { "By its weight", "Never", "Carried", "Dragged" };

    private float _mass;
    private float _draught;
    private float _breakSpeed;

    public IReadOnlyList<string> Matters { get; }

    public IReadOnlyList<string> Handles
    {
        get { return HandleNames; }
    }

    public int MatterIndex
    {
        get { return _file.Matter; }
        set
        {
            if (value >= 0 && value != _file.Matter)
            {
                _file.Matter = value;
                Keep();
            }
        }
    }

    /// <summary>What comes with the matter, in a few words.</summary>
    public string MatterNote
    {
        get
        {
            PropMatter matter = _matter.Get(_file.Matter);
            string note = "Burns";
            if (matter.BurnSeconds <= 0)
            {
                note = "Does not burn";
            }

            if (matter.BreakSpeed > 0)
            {
                note += ", breaks";
            }

            if (matter.Bounce >= 0.3f)
            {
                note += ", bounces";
            }

            if (matter.Friction <= 0.35f)
            {
                note += ", slides easily";
            }

            return note + ".";
        }
    }

    /// <summary>In kilograms: its own, or what its matter and its size give; 0 is that again.</summary>
    public double Mass
    {
        get
        {
            float mass = _file.Mass;
            if (mass <= 0)
            {
                mass = _mass;
            }

            return Math.Round(mass, 1);
        }
        set
        {
            _file.Mass = (float)value;
            Keep();
        }
    }

    public string MatterSummary
    {
        get
        {
            if (Mass <= 0)
            {
                return string.Empty;
            }

            string summary = Mass.ToString("0.#") + " kg, ";
            if (_draught >= 1)
            {
                return summary + "sinks";
            }

            return summary + "floats " + (_draught * 100).ToString("0") + " % under";
        }
    }

    public int BodyIndex
    {
        get { return (int)_file.Body; }
        set
        {
            if (value >= 0 && value != (int)_file.Body)
            {
                _file.Body = (PropBodyType)value;
                Keep();
            }
        }
    }

    public bool IsStill
    {
        get { return _file.Body == PropBodyType.Still; }
    }

    public bool IsTaken
    {
        get { return _file.Body == PropBodyType.Loose || _file.Loosens > 0; }
    }

    public bool ComesLoose
    {
        get { return _file.Loosens > 0; }
        set
        {
            if (value == ComesLoose)
            {
                return;
            }

            _file.Loosens = 0;
            if (value)
            {
                _file.Loosens = KnockedLoose;
            }

            Keep();
        }
    }

    public int HandleIndex
    {
        get { return (int)_file.Handle; }
        set
        {
            if (value >= 0 && value != (int)_file.Handle)
            {
                _file.Handle = (PropHandleType)value;
                Keep();
            }
        }
    }

    public bool Breaks
    {
        get { return _file.Break is not null; }
        set
        {
            if (value == Breaks)
            {
                return;
            }

            _file.Break = null;
            if (value)
            {
                _file.Break = new PropBreak();
                if (_matter.Get(_file.Matter).BreakSpeed <= 0)
                {
                    _file.Break.Speed = BreaksAt;
                }
            }

            Keep();
        }
    }

    public int BreakIndex
    {
        get
        {
            if (_file.Break is null)
            {
                return 0;
            }

            return (int)_file.Break.Type;
        }
        set
        {
            if (_file.Break is not null && value >= 0 && value != BreakIndex)
            {
                _file.Break.Type = (PropBreakType)value;
                Keep();
            }
        }
    }

    public bool IsSplintering
    {
        get { return _file.Break is not null && _file.Break.Type == PropBreakType.Cells; }
    }

    /// <summary>In metres a second: its own, or its matter's; 0 is that again.</summary>
    public double BreakSpeed
    {
        get
        {
            if (_file.Break is null)
            {
                return 0;
            }

            if (_file.Break.Speed > 0)
            {
                return Math.Round(_file.Break.Speed, 1);
            }

            return Math.Round(_breakSpeed, 1);
        }
        set
        {
            if (_file.Break is not null)
            {
                _file.Break.Speed = (float)value;
                Keep();
            }
        }
    }

    public double Pieces
    {
        get
        {
            if (_file.Break is null)
            {
                return 0;
            }

            return _file.Break.Pieces;
        }
        set
        {
            if (_file.Break is not null)
            {
                _file.Break.Pieces = (int)value;
                Keep();
            }
        }
    }

    public bool CanBurn
    {
        get { return _matter.Get(_file.Matter).BurnSeconds > 0; }
    }

    public bool Burns
    {
        get { return _file.Burns && CanBurn; }
        set
        {
            if (CanBurn && value != _file.Burns)
            {
                _file.Burns = value;
                Keep();
            }
        }
    }

    public bool Marks
    {
        get { return _file.Marks; }
        set
        {
            if (value != _file.Marks)
            {
                _file.Marks = value;
                Keep();
            }
        }
    }

    public string FateSummary
    {
        get
        {
            string breaks = "stays whole";
            if (Breaks)
            {
                breaks = "breaks";
            }

            if (Burns)
            {
                return breaks + ", burns";
            }

            return breaks;
        }
    }

    // Read from the prop as it was made.
    private void Measure()
    {
        Entity prop;
        PropTable? props = _stage!.Trial.FindProps(out prop);
        if (props is null)
        {
            return;
        }

        _mass = props.GetMass(prop);
        _draught = props.GetDraught(prop);
        _breakSpeed = props.Pieces.GetBreakSpeed(prop);
    }
}
