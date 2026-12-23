using Straylight.Extensions.Water.Floats;
using Straylight.Extensions.Water.Wading;
using Straylight.Framework;

namespace Straylight.Extensions.Water;

/// <summary>Runs one step of the water in its place of the frame, what floats and wades in play only, the rest while editing and paused too.</summary>
internal sealed class WaterSystem : GameSystem
{
    private readonly WaterTable _waters;
    private readonly FloatTable _floats;
    private readonly WadeTable _wades;
    private readonly WaterStepType _step;

    public WaterSystem(WaterTable waters, FloatTable floats, WadeTable wades, WaterStepType step)
        : base("Water")
    {
        _waters = waters;
        _floats = floats;
        _wades = wades;
        _step = step;
        bool moves = step == WaterStepType.Float || step == WaterStepType.Wade;
        RunsWhileEditing = !moves;
        RunsWhilePaused = !moves;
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
            case WaterStepType.Float:
                _floats.Update(time.Seconds);
                break;
            case WaterStepType.Wade:
                _wades.Update(time.Seconds);
                break;
            default:
                _waters.Present(time.Seconds);
                break;
        }
    }
}
