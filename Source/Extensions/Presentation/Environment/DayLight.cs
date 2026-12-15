using Straylight.Framework.Presentation.Direction.Moods;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Environment;

/// <summary>
/// The hour's light, laid as the mood's lowest layer (<see cref="MoodDirector.WorldPriority"/>): the environment file's values at
/// the world clock's hour, and with a sun path the sun's and the moon's ways and the stars' pole for that day and hour. It writes
/// its layer only when the hour, the file or the path changed, and tells the clock to the facts <c>Time.Hour</c> (the whole hour)
/// and <c>Time.Day</c> when they change.
/// </summary>
public sealed class DayLight
{
    private readonly MoodDirector _mood;
    private readonly WorldClock _clock;
    private readonly EnvironmentLibrary _library;
    private readonly FactDatabase _facts;
    private readonly Tag _hourFact;
    private readonly Tag _dayFact;
    private string _path = "";
    private EnvironmentFile? _file;
    private int _version = -1;
    private SunPath _sun;
    private bool _hasSun;
    private MoodFile? _layerFile;
    private MoodLayerHandle _layer;
    private bool _dirty;
    private float _hour = -1;
    private int _day = -1;
    private int _toldHour = -1;
    private int _toldDay = -1;
    private long _writes;

    public DayLight(MoodDirector mood, WorldClock clock, EnvironmentLibrary library, FactDatabase facts, TagRegistry tags)
    {
        _mood = mood;
        _clock = clock;
        _library = library;
        _facts = facts;
        _hourFact = tags.Declare("Time.Hour");
        _dayFact = tags.Declare("Time.Day");
    }

    /// <summary>The environment the day's light is drawn from; null with none, or one that can't be read.</summary>
    public EnvironmentFile? File
    {
        get
        {
            return _file;
        }
    }

    /// <summary>The sun's path the light turns along; none when no scene set one.</summary>
    public bool HasSunPath
    {
        get
        {
            return _hasSun;
        }
    }

    public SunPath SunPath
    {
        get
        {
            return _sun;
        }
    }

    /// <summary>How many times its layer was written.</summary>
    public long Writes
    {
        get
        {
            return _writes;
        }
    }

    /// <summary>Draws the day's light from the file of the path; an empty path draws none.</summary>
    public void Set(string path)
    {
        if (path == _path)
        {
            return;
        }

        _path = path;
        _version = -1;
    }

    public void SetSunPath(in SunPath sun)
    {
        _sun = sun;
        _hasSun = true;
        _dirty = true;
        if (_layerFile is not null)
        {
            _version = -1;
        }
    }

    /// <summary>No file, no sun path and no layer.</summary>
    public void Clear()
    {
        _path = "";
        _file = null;
        _hasSun = false;
        RemoveLayer();
        _version = _library.Version;
    }

    /// <summary>Once a frame before the mood is built.</summary>
    public void Update()
    {
        if (_version != _library.Version)
        {
            _version = _library.Version;
            _file = null;
            if (_path.Length > 0)
            {
                _file = _library.Find(_path);
            }

            MakeLayer();
        }

        float hour = _clock.Hour;
        int day = _clock.Day;
        TellFacts(hour, day);
        if (_layerFile is null)
        {
            return;
        }

        if (!_dirty && hour == _hour && day == _day)
        {
            return;
        }

        _dirty = false;
        _hour = hour;
        _day = day;
        MoodSample values = _layerFile.Values;
        if (_file is not null)
        {
            _file.Sample(hour, values.Numbers);
        }

        if (_hasSun)
        {
            _sun.Apply(day, hour, values);
        }

        _writes++;
        _mood.MarkChanged();
    }

    private void MakeLayer()
    {
        RemoveLayer();
        if (_file is null && !_hasSun)
        {
            return;
        }

        MoodFile layer = new MoodFile("Environment " + _path);
        if (_file is not null)
        {
            for (int i = 0; i < _file.Count; i++)
            {
                layer.Name(_file.GetValue(i));
            }
        }

        if (_hasSun)
        {
            layer.Name(MoodValues.SunDirection);
            layer.Name(MoodValues.MoonDirection);
            layer.Name(MoodValues.StarPole);
        }

        _layerFile = layer;
        _layer = _mood.AddLayer(layer, 1, MoodDirector.WorldPriority, 0);
        _dirty = true;
    }

    private void RemoveLayer()
    {
        if (_layerFile is null)
        {
            return;
        }

        _mood.RemoveLayer(_layer, 0);
        _layerFile = null;
        _layer = MoodLayerHandle.None;
    }

    private void TellFacts(float hour, int day)
    {
        int whole = (int)hour;
        if (whole != _toldHour)
        {
            _toldHour = whole;
            _facts.Set(_hourFact, FactValue.From(whole));
        }

        if (day != _toldDay)
        {
            _toldDay = day;
            _facts.Set(_dayFact, FactValue.From(day));
        }
    }
}
