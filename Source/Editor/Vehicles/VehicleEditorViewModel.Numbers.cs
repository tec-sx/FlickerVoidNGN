using System;
using System.Numerics;

using Straylight.Editor.Core.Vehicles;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Vehicles;

/// <summary>The rows of the size, the engine, the road and the ride, in the units one thinks in.</summary>
public sealed partial class VehicleEditorViewModel
{
    private const float Quick = 50 / VehicleFigures.KilometresAnHour;

    public double Mass
    {
        get { return Math.Round(_file.Mass); }
        set
        {
            float share = (float)value / _file.Mass;
            _file.Mass = (float)value;
            VehicleAxle[] axles = _file.Wheels.Axles;
            for (int i = 0; i < axles.Length; i++)
            {
                axles[i].Brake = MathF.Round(axles[i].Brake * share);
                axles[i].HandBrake = MathF.Round(axles[i].HandBrake * share);
            }

            Keep();
        }
    }

    public double Wheelbase
    {
        get { return Math.Round(VehicleReshape.GetWheelbase(_file), 2); }
        set
        {
            VehicleReshape.SetWheelbase(_file, (float)value);
            Keep();
        }
    }

    public double Width
    {
        get { return Math.Round(VehicleReshape.GetWidth(_file), 2); }
        set
        {
            VehicleReshape.SetWidth(_file, (float)value);
            Keep();
        }
    }

    /// <summary>A wheel across, in centimetres.</summary>
    public double WheelSize
    {
        get { return Math.Round(_file.Wheels.Radius * 200); }
        set
        {
            VehicleReshape.SetRadius(_file, (float)value / 200);
            Keep();
        }
    }

    public string SizeSummary
    {
        get { return Wheelbase.ToString("0.00") + " m between axles"; }
    }

    public double Torque
    {
        get { return Math.Round(_file.Drive.Torque); }
        set
        {
            _file.Drive.Torque = (float)value;
            Keep();
        }
    }

    /// <summary>In kilometres an hour. The engine keeps its pull, so a faster one is made stronger.</summary>
    public double TopSpeed
    {
        get { return Math.Round(_file.Drive.TopSpeed * VehicleFigures.KilometresAnHour); }
        set
        {
            float before = _file.Drive.TopSpeed;
            _file.Drive.TopSpeed = (float)value / VehicleFigures.KilometresAnHour;
            _file.Drive.Torque = MathF.Round(_file.Drive.Torque * _file.Drive.TopSpeed / before);
            Keep();
        }
    }

    public double ReverseSpeed
    {
        get { return Math.Round(_file.Drive.ReverseSpeed * VehicleFigures.KilometresAnHour); }
        set
        {
            _file.Drive.ReverseSpeed = (float)value / VehicleFigures.KilometresAnHour;
            Keep();
        }
    }

    /// <summary>How many gears one hears it change through; it pulls the same in each.</summary>
    public int GearIndex
    {
        get { return _file.Sounds.Gears - 1; }
        set
        {
            if (value >= 0 && value != GearIndex)
            {
                _file.Sounds.Gears = value + 1;
                Keep();
            }
        }
    }

    /// <summary>Gives the engine another curve of the share of its torque over the share of its redline.</summary>
    public void SetCurve(Vector2[] points)
    {
        _file.Drive.Curve = points;
        Keep();
    }

    public string EngineSummary
    {
        get { return Torque.ToString("0") + " Nm, " + TopSpeed.ToString("0") + " km/h"; }
    }

    /// <summary>What the engine comes to: how soon it is at 50 km/h and what it climbs.</summary>
    public string EngineFigures
    {
        get
        {
            float seconds = VehicleFigures.GetSeconds(_file, Quick);
            string climbs = "climbs up to " + VehicleFigures.GetClimb(_file).ToString("0") + " %";
            if (float.IsInfinity(seconds))
            {
                return "Never at 50 km/h, " + climbs;
            }

            return "0 to 50 km/h in about " + seconds.ToString("0.0") + " s, " + climbs;
        }
    }

    public double Grip
    {
        get { return Math.Round(_file.Drive.Grip * 100.0); }
        set
        {
            _file.Drive.Grip = (float)value / 100;
            Keep();
        }
    }

    /// <summary>How far the wheels that steer turn, in degrees; every steered axle by the same share.</summary>
    public double Steer
    {
        get { return Math.Round(VehicleFigures.GetSteer(_file)); }
        set
        {
            float before = VehicleFigures.GetSteer(_file);
            VehicleAxle[] axles = _file.Wheels.Axles;
            for (int i = 0; i < axles.Length && before > 0; i++)
            {
                axles[i].Steer *= (float)value / before;
            }

            if (before <= 0 && axles.Length > 0)
            {
                axles[0].Steer = (float)value;
            }

            Keep();
        }
    }

    /// <summary>The speed past which the wheels turn ever less, in kilometres an hour.</summary>
    public double SteerSpeed
    {
        get { return Math.Round(_file.Drive.SteerSpeed * VehicleFigures.KilometresAnHour); }
        set
        {
            _file.Drive.SteerSpeed = (float)value / VehicleFigures.KilometresAnHour;
            Keep();
        }
    }

    public string RoadSummary
    {
        get
        {
            float circle = VehicleFigures.GetTurningCircle(_file);
            return "turns in " + circle.ToString("0.0") + " m";
        }
    }

    /// <summary>How often a second its front springs would bounce; the others keep their share of it.</summary>
    public double Firmness
    {
        get
        {
            if (!HasWheels)
            {
                return 1;
            }

            return Math.Round(_file.Wheels.Axles[0].Frequency, 2);
        }
        set
        {
            VehicleAxle[] axles = _file.Wheels.Axles;
            float share = (float)value / axles[0].Frequency;
            for (int i = 0; i < axles.Length; i++)
            {
                axles[i].Frequency = MathF.Round(axles[i].Frequency * share, 3);
            }

            Keep();
        }
    }

    /// <summary>How soon the bouncing stops, in percent of stopping at once.</summary>
    public double Damping
    {
        get
        {
            if (!HasWheels)
            {
                return 0;
            }

            return Math.Round(_file.Wheels.Axles[0].Damping * 100.0);
        }
        set
        {
            for (int i = 0; i < _file.Wheels.Axles.Length; i++)
            {
                _file.Wheels.Axles[i].Damping = (float)value / 100;
            }

            Keep();
        }
    }

    /// <summary>How far a wheel goes up from rest, in centimetres.</summary>
    public double Travel
    {
        get
        {
            if (!HasWheels)
            {
                return 0;
            }

            return Math.Round(_file.Wheels.Axles[0].Travel * 100.0);
        }
        set
        {
            for (int i = 0; i < _file.Wheels.Axles.Length; i++)
            {
                _file.Wheels.Axles[i].Travel = (float)value / 100;
            }

            Keep();
        }
    }

    /// <summary>What holds the two wheels of an axle level, in kilonewtons a metre.</summary>
    public double AntiRoll
    {
        get { return Math.Round(_file.Drive.AntiRoll / 1000.0, 2); }
        set
        {
            _file.Drive.AntiRoll = (float)(value * 1000);
            Keep();
        }
    }

    /// <summary>Whether it leans into its turns, as a motorcycle.</summary>
    public bool Leans
    {
        get { return _file.Drive.Lean > 0; }
    }

    public double Lean
    {
        get { return Math.Round(_file.Drive.Lean); }
        set
        {
            _file.Drive.Lean = (float)Math.Max(value, 1);
            Keep();
        }
    }

    public string RideSummary
    {
        get { return "leans " + VehicleFigures.GetLean(_file).ToString("0.0") + "°"; }
    }

    /// <summary>A boat's, in metres a second squared.</summary>
    public double Thrust
    {
        get { return Math.Round(GetBoat().Thrust, 2); }
        set
        {
            VehicleBoat boat = GetBoat();
            float share = (float)value / MathF.Max(boat.Thrust, 0.01f);
            boat.ReverseThrust = MathF.Round(boat.ReverseThrust * share, 3);
            boat.Thrust = (float)value;
            Keep();
        }
    }

    public double Rudder
    {
        get { return Math.Round(GetBoat().Rudder, 2); }
        set
        {
            GetBoat().Rudder = (float)value;
            Keep();
        }
    }

    /// <summary>How much of its hull is under water, in percent.</summary>
    public double Draught
    {
        get { return Math.Round(100 / GetBoat().Buoyancy); }
        set
        {
            GetBoat().Buoyancy = 100 / (float)value;
            Keep();
        }
    }

    /// <summary>The knock it dents at and the one that wrecks it, in kilometres an hour.</summary>
    public double DentSpeed
    {
        get { return Math.Round(_file.Damage.DentSpeed * VehicleFigures.KilometresAnHour); }
        set
        {
            _file.Damage.DentSpeed = (float)value / VehicleFigures.KilometresAnHour;
            _file.Damage.WreckSpeed = MathF.Max(_file.Damage.WreckSpeed, _file.Damage.DentSpeed + 1);
            Keep();
        }
    }

    public double WreckSpeed
    {
        get { return Math.Round(_file.Damage.WreckSpeed * VehicleFigures.KilometresAnHour); }
        set
        {
            _file.Damage.WreckSpeed = MathF.Max((float)value / VehicleFigures.KilometresAnHour, _file.Damage.DentSpeed + 1);
            Keep();
        }
    }

    public bool BreaksDown
    {
        get { return _file.Damage.BreaksDown; }
        set
        {
            if (value != BreaksDown)
            {
                _file.Damage.BreaksDown = value;
                Keep();
            }
        }
    }

    public string DamageSummary
    {
        get { return "dents at " + DentSpeed.ToString("0") + " km/h"; }
    }

    // One that is no boat answers as one that stands still, for the rows not shown.
    private VehicleBoat GetBoat()
    {
        if (_file.Boat is not null)
        {
            return _file.Boat;
        }

        VehicleBoat none = new VehicleBoat();
        none.Buoyancy = 1;
        return none;
    }
}
