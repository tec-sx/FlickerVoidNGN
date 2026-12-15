using Straylight.Framework.Rules;

namespace Straylight.Framework.Saves;

/// <summary>The world clock's share of a save: the day, the hour and how fast it runs.</summary>
public sealed class ClockSection : SaveSection
{
    private readonly WorldClock _clock;
    private int _startDay;
    private float _startHour;
    private float _startSpeed;

    /// <summary>The clock's time and speed now are where a new game starts it.</summary>
    public ClockSection(WorldClock clock)
    {
        _clock = clock;
        CaptureStart();
    }

    public override string Name
    {
        get
        {
            return "clock";
        }
    }

    public override int Version
    {
        get
        {
            return 1;
        }
    }

    public override void Write(SaveWriter writer)
    {
        writer.Write(_clock.Day);
        writer.Write(_clock.Hour);
        writer.Write(_clock.Speed);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        int day = reader.ReadInt();
        float hour = reader.ReadNumber();
        float speed = reader.ReadNumber();
        _clock.Set(day, hour);
        _clock.Speed = speed;
    }

    /// <summary>The clock's time and speed now are where a new game starts it: once the game's first scene is set up.</summary>
    public void CaptureStart()
    {
        _startDay = _clock.Day;
        _startHour = _clock.Hour;
        _startSpeed = _clock.Speed;
    }

    public override void Reset()
    {
        _clock.Set(_startDay, _startHour);
        _clock.Speed = _startSpeed;
    }
}
