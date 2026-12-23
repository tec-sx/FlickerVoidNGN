using System.Numerics;

using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>
/// The frame's data: its cameras, lights and everything to draw, with no entities and no names. What comes in thousands is a
/// table with one array per field; what comes in ones and tens is a short array. Framework fills it each frame and the renderer
/// draws it; its arrays are made once and reused, so a frame that holds no more than the last allocates nothing.
/// </summary>
public sealed class RenderScene
{
    public readonly MeshInstances Meshes = new MeshInstances();
    public readonly PointLights PointLights = new PointLights();
    public readonly SpotLights SpotLights = new SpotLights();
    public readonly FogVolumes FogVolumes = new FogVolumes();
    public readonly ProbeVolumes ProbeVolumes = new ProbeVolumes();
    public readonly InstanceBatches InstanceBatches = new InstanceBatches();
    public readonly IndoorVolumes Indoors = new IndoorVolumes();
    public readonly WaterSurfaces Waters = new WaterSurfaces();
    public readonly TouchPoints Touches = new TouchPoints();

    /// <summary>
    /// The row of <see cref="Indoors"/> the camera looks into, or -1: whatever stands between the camera and its box is cut away from
    /// the view (never from shadows) but for meshes marked <see cref="MeshFlags.Uncut"/>, and the world outside it is muted by its
    /// <see cref="IndoorVolumes.OutsideMuted"/>.
    /// </summary>
    public int Cutaway = -1;

    /// <summary>The poses the mesh rows name; begun each frame by whatever animates, never by <see cref="Clear"/>.</summary>
    public readonly SkinPalette Skins = new SkinPalette();

    /// <summary>The cameras the scene names, the first drawn when the renderer is given none.</summary>
    public CameraSetup[] Cameras = new CameraSetup[4];
    public int CameraCount;

    /// <summary>Whether the depth fade is measured from <see cref="Focus"/>, a point in the world, rather than from the camera.</summary>
    public bool HasFocus;
    public Vector3 Focus;

    /// <summary>Whether the sky is painted by <see cref="Sky"/>'s mask; without one it is the mood's plain gradient.</summary>
    public bool HasSky;
    public RenderSky Sky;

    /// <summary>
    /// The ground's colour seen from above, linear when read, its alpha 0 where there is no ground, for what stands or lies on it, such
    /// as grass, to take its hue from; none without a ground.
    /// </summary>
    public TextureHandle GroundColor;

    /// <summary>Where <see cref="GroundColor"/> lies: the world's x and z of its first corner, then 1 over its width and its depth in metres.</summary>
    public Vector4 GroundColorRect;

    /// <summary>
    /// How many seconds of weather the scene has seen, which wind, rain and drifting fog stand at: whoever draws the scene moves it
    /// on with the game's time, so they rest while the game does.
    /// </summary>
    public double Time;

    /// <summary>How many times the first camera has cut to a new view, so effects that build on earlier frames start afresh when it changes.</summary>
    public uint Cuts;

    public void AddCamera(in CameraSetup camera)
    {
        int index = CameraCount;
        if (index == Cameras.Length)
        {
            int capacity = TableArrays.Grown(Cameras.Length, index + 1);
            TableArrays.Resize(ref Cameras, capacity);
        }

        Cameras[index] = camera;
        CameraCount = index + 1;
    }

    /// <summary>Sets every count to 0 but the poses'; no memory is given back.</summary>
    public void Clear()
    {
        Meshes.Clear();
        PointLights.Clear();
        SpotLights.Clear();
        FogVolumes.Clear();
        ProbeVolumes.Clear();
        InstanceBatches.Clear();
        Indoors.Clear();
        Waters.Clear();
        Touches.Clear();
        Cutaway = -1;
        CameraCount = 0;
        HasFocus = false;
        Focus = Vector3.Zero;
        Cuts = 0;
        Time = 0;
        HasSky = false;
        Sky = new RenderSky();
        GroundColor = TextureHandle.None;
        GroundColorRect = Vector4.Zero;
    }

    /// <summary>Holds what <paramref name="other"/> holds from now, such as a dissolve drawing another renderer's scene.</summary>
    public void CopyFrom(RenderScene other)
    {
        Meshes.CopyFrom(other.Meshes);
        PointLights.CopyFrom(other.PointLights);
        SpotLights.CopyFrom(other.SpotLights);
        FogVolumes.CopyFrom(other.FogVolumes);
        ProbeVolumes.CopyFrom(other.ProbeVolumes);
        InstanceBatches.CopyFrom(other.InstanceBatches);
        Indoors.CopyFrom(other.Indoors);
        Waters.CopyFrom(other.Waters);
        Touches.CopyFrom(other.Touches);
        Cutaway = other.Cutaway;
        Skins.CopyFrom(other.Skins);
        TableArrays.Copy(other.Cameras, ref Cameras, other.CameraCount);
        CameraCount = other.CameraCount;
        HasFocus = other.HasFocus;
        Focus = other.Focus;
        Cuts = other.Cuts;
        Time = other.Time;
        HasSky = other.HasSky;
        Sky = other.Sky;
        GroundColor = other.GroundColor;
        GroundColorRect = other.GroundColorRect;
    }
}
