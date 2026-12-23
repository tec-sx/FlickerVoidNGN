using System.Globalization;

using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Data;

/// <summary>A number of the preview: what it was, what it becomes, and both as parts of its range for the bar.</summary>
public sealed class PreviewRowViewModel
{
    private readonly PreviewLine _line;

    public PreviewRowViewModel(PreviewLine line)
    {
        _line = line;
        Before = Write(line.Before);
        After = Write(line.After);
    }

    public string Name
    {
        get
        {
            return _line.Name;
        }
    }

    public string Before { get; }

    public string After { get; }

    public bool IsChanged
    {
        get
        {
            return Before != After;
        }
    }

    public bool IsBetter
    {
        get
        {
            return IsChanged && _line.After > _line.Before != _line.LessIsBetter;
        }
    }

    public bool IsWorse
    {
        get
        {
            return IsChanged && !IsBetter;
        }
    }

    public bool HasBar
    {
        get
        {
            return _line.Most > _line.Least;
        }
    }

    /// <summary>The part of the bar that stays, from 0 to 1.</summary>
    public double Kept
    {
        get
        {
            float smaller = Math.Min(_line.Before, _line.After);
            return GetShare(smaller);
        }
    }

    /// <summary>The part up to the greater of both, whose rest past <see cref="Kept"/> is what is won or lost.</summary>
    public double Reached
    {
        get
        {
            float greater = Math.Max(_line.Before, _line.After);
            return GetShare(greater);
        }
    }

    private double GetShare(float value)
    {
        if (!HasBar)
        {
            return 0;
        }

        float share = (value - _line.Least) / (_line.Most - _line.Least);
        return Math.Clamp(share, 0, 1);
    }

    private string Write(float value)
    {
        if (_line.IsShare)
        {
            float percent = MathF.Round(value * 100);
            return percent.ToString("0", CultureInfo.InvariantCulture) + " %";
        }

        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
