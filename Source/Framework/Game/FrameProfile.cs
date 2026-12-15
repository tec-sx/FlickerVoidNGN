using System;

namespace Straylight.Framework;

/// <summary>Where the last frame's time went: a row for each step of the frame and each system, in the order they ran.</summary>
public sealed class FrameProfile
{
    private string[] _names = new string[32];
    private double[] _milliseconds = new double[32];
    private int _count;

    public int Count
    {
        get
        {
            return _count;
        }
    }

    public string GetName(int row)
    {
        return _names[row];
    }

    public double GetMilliseconds(int row)
    {
        return _milliseconds[row];
    }

    internal void Clear()
    {
        _count = 0;
    }

    internal void Add(string name, double milliseconds)
    {
        if (_count == _names.Length)
        {
            Array.Resize(ref _names, _count * 2);
            Array.Resize(ref _milliseconds, _count * 2);
        }

        _names[_count] = name;
        _milliseconds[_count] = milliseconds;
        _count++;
    }
}
