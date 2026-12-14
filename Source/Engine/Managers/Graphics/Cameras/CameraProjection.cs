namespace Straylight.Engine.Managers.Graphics.Cameras;

/// <summary>How a camera sees: orthographic by the height it shows, or perspective by its vertical field of view, between its near and far planes.</summary>
public struct CameraProjection
{
    public ProjectionKind Kind;

    /// <summary>How many world units the view shows from bottom to top, for an orthographic camera.</summary>
    public float OrthographicHeight;

    /// <summary>The vertical field of view in degrees, for a perspective camera.</summary>
    public float FieldOfView;

    public float NearPlane;
    public float FarPlane;

    public static CameraProjection Orthographic(float height, float nearPlane, float farPlane)
    {
        CameraProjection projection = new CameraProjection();
        projection.Kind = ProjectionKind.Orthographic;
        projection.OrthographicHeight = height;
        projection.FieldOfView = 60;
        projection.NearPlane = nearPlane;
        projection.FarPlane = farPlane;
        return projection;
    }

    public static CameraProjection Perspective(float fieldOfView, float nearPlane, float farPlane)
    {
        CameraProjection projection = new CameraProjection();
        projection.Kind = ProjectionKind.Perspective;
        projection.OrthographicHeight = 10;
        projection.FieldOfView = fieldOfView;
        projection.NearPlane = nearPlane;
        projection.FarPlane = farPlane;
        return projection;
    }
}
