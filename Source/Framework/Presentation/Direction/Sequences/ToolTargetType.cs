namespace Straylight.Framework.Presentation.Direction.Sequences;

/// <summary>The values of Direction's own tools a track can drive.</summary>
internal enum ToolTargetType : byte
{
    PositionX,
    PositionY,
    PositionZ,
    CameraZoom,
    RailDistance,
    BoomYaw,
    BoomPitch,
    BoomLength,
}
