using Straylight.Extensions.Presentation.Camera.Cues;
using Straylight.Extensions.Presentation.Camera.Transitions;
using Straylight.Framework.Flow;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>
/// The flow nodes "switchCamera" and "fadeScreen", read as their effects are: each asks the director on entering and waits until
/// what it asked for has ended (or a later switch ended it). A save laid back with one waiting goes on at once: the load cut to the
/// saved camera.
/// </summary>
public sealed class CameraNode : FlowNode
{
    private readonly CameraDirector? _director;
    private readonly SwitchCameraEffect? _switch;
    private readonly FadeScreenEffect? _fade;

    public CameraNode(CameraDirector? director, SwitchCameraEffect? switchEffect, FadeScreenEffect? fade)
    {
        _director = director;
        _switch = switchEffect;
        _fade = fade;
    }

    public override void Enter(FlowRun run)
    {
        int number = 0;
        if (_switch is not null)
        {
            number = _switch.Request();
        }
        else if (_fade is not null)
        {
            number = _fade.Request();
        }

        run.State = number;
    }

    public override FlowStatusType Update(FlowRun run, float seconds)
    {
        if (_director is null || _director.HasEnded((int)run.State))
        {
            return FlowStatusType.Done;
        }

        return FlowStatusType.Waiting;
    }

    public override void Resume(FlowRun run)
    {
        run.State = 0;
    }
}
