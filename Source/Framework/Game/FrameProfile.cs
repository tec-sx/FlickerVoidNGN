using System;

namespace Straylight.Framework;

/// <summary>
/// Where the last frame's time went: a row for each step of the frame and each system, in the order they ran; while a frame runs,
/// its rows so far, and the frame before it whole (<see cref="PreviousCount"/>), for what reads the profile inside a frame.
/// </summary>
public sealed class FrameProfile
{
    private string[] _names = new string[32];
    private double[] _milliseconds = new double[32];
    private int _count;
    private string[] _previousNames = new string[32];
    private double[] _previousMilliseconds = new double[32];
    private int _previousCount;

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

    /// <summary>The rows of the frame before the one running, or of the last frame between frames' ends and starts.</summary>
    public int PreviousCount
    {
        get
        {
            return _previousCount;
        }
    }

    public string GetPreviousName(int row)
    {
        return _previousNames[row];
    }

    public double GetPreviousMilliseconds(int row)
    {
        return _previousMilliseconds[row];
    }

    // The rows measured become the previous frame's, their arrays swapped, so nothing is copied.
    internal void Clear()
    {
        string[] names = _previousNames;
        double[] milliseconds = _previousMilliseconds;
        _previousNames = _names;
        _previousMilliseconds = _milliseconds;
        _previousCount = _count;
        _names = names;
        _milliseconds = milliseconds;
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
