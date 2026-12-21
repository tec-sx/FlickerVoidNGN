namespace Straylight.Engine.Services.Time;

/// <summary>
/// Where the frames' time goes, each part in milliseconds averaged over about the last 20 frames (a third of a second at 60 frames a
/// second): the fixed steps and how many ran, the
/// frame's systems, and what the drawing reports of its own (the interface, the scene and the wait for the screen).
/// </summary>
public sealed class FrameTimes
{
    private const double Blend = 0.05;

    private double _steps;
    private int _stepCount;
    private double _systems;
    private double _interface;
    private double _drawing;
    private double _waiting;
    private bool _started;
    private double _averageSteps;
    private double _averageStepCount;
    private double _averageSystems;
    private double _averageInterface;
    private double _averageDrawing;
    private double _averageWaiting;

    /// <summary>The fixed steps' time a frame.</summary>
    public double Steps => _averageSteps;

    public double StepsPerFrame => _averageStepCount;

    /// <summary>The frame's systems, the drawing's included.</summary>
    public double Systems => _averageSystems;

    /// <summary>The interfaces drawn over the scene, updated and drawn.</summary>
    public double Interface => _averageInterface;

    /// <summary>The scene's drawing on the CPU: recording and sending the frame's commands.</summary>
    public double Drawing => _averageDrawing;

    /// <summary>The wait for a frame to draw into and to show it.</summary>
    public double Waiting => _averageWaiting;

    /// <summary>Adds a step's time to the frame; like every part's, a time that is not finite is left out, as it would stay in the average for good.</summary>
    public void AddStep(double milliseconds)
    {
        if (double.IsFinite(milliseconds))
        {
            _steps += milliseconds;
        }

        _stepCount++;
    }

    public void AddSystems(double milliseconds)
    {
        if (double.IsFinite(milliseconds))
        {
            _systems += milliseconds;
        }
    }

    public void AddInterface(double milliseconds)
    {
        if (double.IsFinite(milliseconds))
        {
            _interface += milliseconds;
        }
    }

    public void AddDrawing(double milliseconds)
    {
        if (double.IsFinite(milliseconds))
        {
            _drawing += milliseconds;
        }
    }

    public void AddWaiting(double milliseconds)
    {
        if (double.IsFinite(milliseconds))
        {
            _waiting += milliseconds;
        }
    }

    /// <summary>Takes the frame's parts into the averages and starts the next frame.</summary>
    public void EndFrame()
    {
        _averageSteps = Average(_averageSteps, _steps);
        _averageStepCount = Average(_averageStepCount, _stepCount);
        _averageSystems = Average(_averageSystems, _systems);
        _averageInterface = Average(_averageInterface, _interface);
        _averageDrawing = Average(_averageDrawing, _drawing);
        _averageWaiting = Average(_averageWaiting, _waiting);
        _started = true;
        _steps = 0;
        _stepCount = 0;
        _systems = 0;
        _interface = 0;
        _drawing = 0;
        _waiting = 0;
    }

    private double Average(double average, double value)
    {
        if (!_started)
        {
            return value;
        }

        return average + ((value - average) * Blend);
    }
}
