using Straylight.Framework.Direction.Cameras;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Direction.Sequences;

/// <summary>
/// Direction's own targets, under <c>Track.</c>: a subject's place along an axis (in its parent's space), a camera's zoom, a rider's
/// distance and a boom's yaw, pitch and length. A subject without the tool is left alone.
/// </summary>
internal sealed class ToolTarget : SequenceTarget
{
    private readonly ToolTargetType _type;
    private readonly TransformManager _transforms;
    private readonly CameraTable _cameras;
    private readonly CameraRailTable _riders;
    private readonly BoomTable _booms;

    public ToolTarget(ToolTargetType type, TransformManager transforms, CameraTable cameras, CameraRailTable riders, BoomTable booms)
    {
        _type = type;
        _transforms = transforms;
        _cameras = cameras;
        _riders = riders;
        _booms = booms;
    }

    public override void Set(Entity subject, float value)
    {
        switch (_type)
        {
            case ToolTargetType.PositionX:
            case ToolTargetType.PositionY:
            case ToolTargetType.PositionZ:
                SetPosition(subject, value);
                break;
            case ToolTargetType.CameraZoom:
                if (_cameras.Has(subject))
                {
                    _cameras.SetZoom(subject, value);
                }

                break;
            case ToolTargetType.RailDistance:
                if (_riders.Has(subject))
                {
                    _riders.SetDistance(subject, value);
                }

                break;
            case ToolTargetType.BoomYaw:
                if (_booms.Has(subject))
                {
                    float pitch = _booms.GetPitch(subject);
                    _booms.SetTurn(subject, value, pitch);
                }

                break;
            case ToolTargetType.BoomPitch:
                if (_booms.Has(subject))
                {
                    float yaw = _booms.GetYaw(subject);
                    _booms.SetTurn(subject, yaw, value);
                }

                break;
            default:
                if (_booms.Has(subject))
                {
                    _booms.SetLength(subject, value);
                }

                break;
        }
    }

    private void SetPosition(Entity subject, float value)
    {
        if (!_transforms.Has(subject))
        {
            return;
        }

        Transform local = _transforms.GetLocal(subject);
        if (_type == ToolTargetType.PositionX)
        {
            local.Position.X = value;
        }
        else if (_type == ToolTargetType.PositionY)
        {
            local.Position.Y = value;
        }
        else
        {
            local.Position.Z = value;
        }

        _transforms.SetCarrier(subject, CarrierReason.Code, true);
        _transforms.SetLocal(subject, in local);
    }
}
