namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>What moves a rider along its rail: the point of the rail nearest its target, or a distance code or a sequence sets.</summary>
public enum CameraRailDriveType : byte
{
    Target,
    Distance,
}
