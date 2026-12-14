using System;
using System.Diagnostics;

using Straylight.Engine.Managers.Graphics.Commands;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>
/// What each step of a renderer's frame took on the CPU and the GPU, averaged over a window of frames and published when the window
/// is over, so the numbers hold still long enough to read. One row per step, one array per field; GPU times come a few frames late,
/// from the command list's last submission, matched to rows by the timers' names, and a timer nested in a step lists right after it.
/// </summary>
public sealed class RenderProfile
{
    /// <summary>About a second at 60 frames a second.</summary>
    public const int DefaultWindow = 60;

    /// <summary>The most rows: the renderer's own steps, the passes added to it and the timers nested in them; the rest are not timed.</summary>
    public const int MostRows = 64;

    /// <summary>The GPU timer round a renderer's whole frame, which its passes' timers nest in.</summary>
    public const string FrameTimer = "Renderer";

    private const int MostDepth = 32;

    private readonly string[] _names = new string[MostRows];
    private readonly int[] _depths = new int[MostRows];
    private readonly int[] _parents = new int[MostRows];
    private readonly long[] _frameCpu = new long[MostRows];
    private readonly double[] _frameGpu = new double[MostRows];
    private readonly bool[] _cpuThisFrame = new bool[MostRows];
    private readonly bool[] _gpuThisFrame = new bool[MostRows];
    private readonly long[] _cpuTotal = new long[MostRows];
    private readonly int[] _cpuFrames = new int[MostRows];
    private readonly double[] _gpuTotal = new double[MostRows];
    private readonly int[] _gpuFrames = new int[MostRows];
    private readonly int[] _nesting = new int[MostDepth];

    private readonly string[] _publishedNames = new string[MostRows];
    private readonly int[] _publishedDepths = new int[MostRows];
    private readonly double[] _publishedCpu = new double[MostRows];
    private readonly double[] _publishedGpu = new double[MostRows];

    private int _rowCount;
    private int _lastMatch;
    private int _window;
    private int _frames;
    private int _publishedCount;
    private int _windows;
    private long _wholeCpu;
    private long _wholeCpuTotal;
    private int _wholeCpuFrames;
    private double _wholeGpu;
    private double _wholeGpuTotal;
    private int _wholeGpuFrames;
    private double _frameCpuMilliseconds;
    private double _frameGpuMilliseconds;

    /// <summary>A profile publishing every so many frames, with a row for each step, in the order they run.</summary>
    internal RenderProfile(int window, string[] steps)
    {
        Window = window;
        for (int index = 0; index < steps.Length; index++)
        {
            Row(steps[index]);
        }
    }

    /// <summary>The frames each window averages over, at least 1; a change takes hold as the window under way ends.</summary>
    public int Window
    {
        get
        {
            return _window;
        }

        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _window = value;
        }
    }

    /// <summary>How many windows were published, so a reader can tell new numbers from the last.</summary>
    public int Windows => _windows;

    /// <summary>The rows of the last window that ran in it, each followed by those nested in it; none before the first window is over.</summary>
    public int Count => _publishedCount;

    public ReadOnlySpan<string> Names
    {
        get { return new ReadOnlySpan<string>(_publishedNames, 0, _publishedCount); }
    }

    /// <summary>How many timers a row's timer is nested in, below the renderer's frame.</summary>
    public ReadOnlySpan<int> Depths
    {
        get { return new ReadOnlySpan<int>(_publishedDepths, 0, _publishedCount); }
    }

    /// <summary>A row's average CPU time a frame, over the frames it ran in.</summary>
    public ReadOnlySpan<double> CpuMilliseconds
    {
        get { return new ReadOnlySpan<double>(_publishedCpu, 0, _publishedCount); }
    }

    /// <summary>A row's average GPU time a frame, over the frames it was timed in; zero where the GPU writes no timestamps.</summary>
    public ReadOnlySpan<double> GpuMilliseconds
    {
        get { return new ReadOnlySpan<double>(_publishedGpu, 0, _publishedCount); }
    }

    /// <summary>The average CPU time of the renderer's whole frame, steps and what lies between them.</summary>
    public double FrameCpuMilliseconds => _frameCpuMilliseconds;

    /// <summary>The average GPU time of the renderer's whole frame, its frame timer's.</summary>
    public double FrameGpuMilliseconds => _frameGpuMilliseconds;

    /// <summary>The row of the name, made on first ask; -1 once <see cref="MostRows"/> are taken.</summary>
    internal int Row(string name)
    {
        int found = Find(name);
        if (found >= 0)
        {
            return found;
        }

        return Add(name, 0, -1);
    }

    /// <summary>The name of a row, the very string its timer is opened with, so timers find their rows at the first look.</summary>
    internal string NameOf(int row)
    {
        return _names[row];
    }

    /// <summary>Adds CPU time, in <see cref="Stopwatch"/> ticks, to a row's this frame; a step timed while it prepares and records adds both.</summary>
    internal void AddCpu(int row, long ticks)
    {
        if (row < 0)
        {
            return;
        }

        _frameCpu[row] += ticks;
        _cpuThisFrame[row] = true;
    }

    /// <summary>Adds the CPU time of the renderer's whole frame, in <see cref="Stopwatch"/> ticks.</summary>
    internal void AddFrame(long ticks)
    {
        _wholeCpu += ticks;
    }

    /// <summary>
    /// Adds a frame's GPU timers to this frame: the first is the renderer's frame timer and the rest are nested in it, in the order
    /// they were opened, as a command list reports them.
    /// </summary>
    internal void AddGpu(ReadOnlySpan<GpuTiming> timings)
    {
        if (timings.Length == 0)
        {
            return;
        }

        int baseDepth = timings[0].Depth;
        _wholeGpu += timings[0].Milliseconds;
        for (int index = 1; index < timings.Length; index++)
        {
            GpuTiming timing = timings[index];
            int depth = timing.Depth - baseDepth - 1;
            if (depth < 0 || depth >= MostDepth)
            {
                continue;
            }

            int row = Find(timing.Name);
            if (row < 0)
            {
                int parent = -1;
                if (depth > 0)
                {
                    parent = _nesting[depth - 1];
                }

                row = Add(timing.Name, depth, parent);
                if (row < 0)
                {
                    continue;
                }
            }

            _nesting[depth] = row;
            _frameGpu[row] += timing.Milliseconds;
            _gpuThisFrame[row] = true;
        }
    }

    /// <summary>Ends the frame, and publishes the averages when it ends a window.</summary>
    internal void EndFrame()
    {
        for (int row = 0; row < _rowCount; row++)
        {
            if (_cpuThisFrame[row])
            {
                _cpuTotal[row] += _frameCpu[row];
                _cpuFrames[row]++;
            }

            if (_gpuThisFrame[row])
            {
                _gpuTotal[row] += _frameGpu[row];
                _gpuFrames[row]++;
            }

            _frameCpu[row] = 0;
            _frameGpu[row] = 0;
            _cpuThisFrame[row] = false;
            _gpuThisFrame[row] = false;
        }

        if (_wholeCpu > 0)
        {
            _wholeCpuTotal += _wholeCpu;
            _wholeCpuFrames++;
        }

        if (_wholeGpu > 0)
        {
            _wholeGpuTotal += _wholeGpu;
            _wholeGpuFrames++;
        }

        _wholeCpu = 0;
        _wholeGpu = 0;
        _frames++;
        if (_frames < _window)
        {
            return;
        }

        Publish();
        _frames = 0;
    }

    private void Publish()
    {
        _publishedCount = 0;
        PublishNested(-1);
        double ticksPerMillisecond = Stopwatch.Frequency / 1000.0;
        _frameCpuMilliseconds = Average(_wholeCpuTotal, _wholeCpuFrames) / ticksPerMillisecond;
        _frameGpuMilliseconds = Average(_wholeGpuTotal, _wholeGpuFrames);
        _wholeCpuTotal = 0;
        _wholeCpuFrames = 0;
        _wholeGpuTotal = 0;
        _wholeGpuFrames = 0;
        for (int row = 0; row < _rowCount; row++)
        {
            _cpuTotal[row] = 0;
            _cpuFrames[row] = 0;
            _gpuTotal[row] = 0;
            _gpuFrames[row] = 0;
        }

        _windows++;
    }

    /// <summary>Publishes the rows nested in the parent that ran in the window, in the order they were made, each followed by its own.</summary>
    private void PublishNested(int parent)
    {
        double ticksPerMillisecond = Stopwatch.Frequency / 1000.0;
        for (int row = 0; row < _rowCount; row++)
        {
            if (_parents[row] != parent)
            {
                continue;
            }

            if (_cpuFrames[row] > 0 || _gpuFrames[row] > 0)
            {
                int at = _publishedCount;
                _publishedNames[at] = _names[row];
                _publishedDepths[at] = _depths[row];
                _publishedCpu[at] = Average(_cpuTotal[row], _cpuFrames[row]) / ticksPerMillisecond;
                _publishedGpu[at] = Average(_gpuTotal[row], _gpuFrames[row]);
                _publishedCount++;
            }

            PublishNested(row);
        }
    }

    private static double Average(double total, int frames)
    {
        if (frames == 0)
        {
            return 0;
        }

        return total / frames;
    }

    /// <summary>
    /// The row of the name, or -1; the search starts after the last row found, so names that come in the order their rows were made
    /// are found at the first look, by reference before by text.
    /// </summary>
    private int Find(string name)
    {
        int count = _rowCount;
        int row = _lastMatch + 1;
        for (int step = 0; step < count; step++)
        {
            if (row >= count)
            {
                row = 0;
            }

            string candidate = _names[row];
            if ((object)candidate == (object)name || string.Equals(candidate, name, StringComparison.Ordinal))
            {
                _lastMatch = row;
                return row;
            }

            row++;
        }

        return -1;
    }

    private int Add(string name, int depth, int parent)
    {
        if (_rowCount == MostRows)
        {
            return -1;
        }

        int row = _rowCount;
        _names[row] = name;
        _depths[row] = depth;
        _parents[row] = parent;
        _rowCount++;
        _lastMatch = row;
        return row;
    }
}
