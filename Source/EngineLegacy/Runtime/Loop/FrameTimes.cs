namespace FlickerVoid.EngineLegacy.Runtime.Loop;

/// <summary>
/// Where the frames' time goes, each part averaged over about the last second: the fixed steps and how many ran, every frame system,
/// and the parts a host's drawing reports of its own (the interface, the scene's drawing and the wait for the screen). The game
/// records the steps and systems; the debug interface shows them beside the frame rate.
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

    /// <summary>The fixed steps' time a frame, in milliseconds.</summary>
    public double Steps { get; private set; }

    public double StepsPerFrame { get; private set; }

    /// <summary>The frame systems' time a frame, the drawing's included.</summary>
    public double Systems { get; private set; }

    /// <summary>The interfaces drawn over the scene, updated and drawn.</summary>
    public double Interface { get; private set; }

    /// <summary>The scene's drawing on the CPU: recording and sending the frame's commands.</summary>
    public double Drawing { get; private set; }

    /// <summary>The wait for a frame to draw into and to show it, which the screen's refresh sets when frames wait for it.</summary>
    public double Waiting { get; private set; }

    public void AddStep(double milliseconds)
    {
        _steps += milliseconds;
        _stepCount++;
    }

    public void AddSystems(double milliseconds) => _systems += milliseconds;

    public void AddInterface(double milliseconds) => _interface += milliseconds;

    public void AddDrawing(double milliseconds) => _drawing += milliseconds;

    public void AddWaiting(double milliseconds) => _waiting += milliseconds;

    /// <summary>Takes the frame's parts into the averages and starts the next frame.</summary>
    public void EndFrame()
    {
        Steps = Average(Steps, _steps);
        StepsPerFrame = Average(StepsPerFrame, _stepCount);
        Systems = Average(Systems, _systems);
        Interface = Average(Interface, _interface);
        Drawing = Average(Drawing, _drawing);
        Waiting = Average(Waiting, _waiting);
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
