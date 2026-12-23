using Straylight.Framework;

namespace Straylight.Extensions.Water;

/// <summary>Runs one step of the bodies of water in its place of the frame, in play and while editing.</summary>
internal sealed class WaterSystem : GameSystem
{
    private readonly WaterTable _waters;
    private readonly WaterStepType _step;

    public WaterSystem(WaterTable waters, WaterStepType step)
        : base("Water")
    {
        _waters = waters;
        _step = step;
        RunsWhileEditing = true;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        switch (_step)
        {
            case WaterStepType.Follow:
                _waters.Follow();
                break;
            case WaterStepType.Bake:
                _waters.TurnChanges();
                _waters.Bake(time.UnscaledSeconds, false);
                break;
            case WaterStepType.BakeLoaded:
                _waters.Bake(0, true);
                break;
            default:
                _waters.Present(time.Seconds);
                break;
        }
    }
}
