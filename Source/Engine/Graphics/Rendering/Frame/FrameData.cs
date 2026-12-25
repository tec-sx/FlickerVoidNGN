using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Graphics.Rendering.Frame;

/// <summary>
/// The start of the frame buffer, as Frame.hlsl reads it: the view (jittered for an upscaler), the sun, the light clusters, the
/// shadow atlas, the irradiance volume, the camera, the fog, the screen shadows, the depth fade, the cutaway and the indoor volumes,
/// the traced shadows and occlusion, the view of the frame before, where the draws start, the depth and the G-buffer, the scene's
/// acceleration structure, the sun's light, the haze, the lit fog volume, the rain, the lit scene behind glass, the reflected world,
/// the sun shadow's colour and darkness, the joints of this frame and the one before, the ground's colour from above, the water, the
/// decals and the clusters that list them, the wind, the leaves' season, the touch map and the focus for what sways, then the
/// cutaway's turn and the house it opens, with where the coats start between its corners. 800 bytes, so the lights after it stay 16-byte aligned.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct FrameData
{
    public const int Size = 800;

    public Matrix4x4 ViewProjection;
    public Vector4 DepthAxis;
    public Vector3 SunDirection;
    public float Ambient;
    public Vector2 TargetSize;
    public float SliceScale;
    public float SliceBias;
    public uint LogarithmicSlices;
    public uint LightCount;
    public uint ClustersOffset;
    public uint IndicesOffset;
    public uint ShadowsOffset;
    public uint SunShadow;
    public uint ShadowAtlas;
    public uint ClampSampler;
    public Vector3 ProbeMin;
    public uint Probes;
    public Vector3 ProbeSize;
    public uint ProbeCountX;
    public uint ProbeCountY;
    public uint ProbeCountZ;
    public Vector2 Jitter;
    public Vector3 CameraPosition;
    public float NearPlane;
    public Vector3 FogColor;
    public float FogDensity;
    public float FogAnisotropy;
    public float FogHeight;
    public float FogHeightFalloff;
    public uint NoiseFrame;
    public Matrix4x4 InverseViewProjection;
    public uint ScreenShadows;
    public float AmbientOcclusion;
    public float AmbientOcclusionRadius;
    public float ContactShadowLength;
    public float FocusDepth;
    public float NearStart;
    public float NearEnd;
    public float NearAmount;
    public float NearBurn;
    public Vector2 NearBurnPadding;
    public float FarStart;
    public float FarEnd;
    public float FarAmount;
    public Vector2 PreviousJitter;
    public Vector3 CutMin;
    public uint Cut;
    public Vector3 CutMax;
    public float CutMuted;
    public uint IndoorCount;
    public uint IndoorsOffset;
    public uint RayShadows;
    public uint RayOcclusion;
    public Matrix4x4 PreviousViewProjection;
    public uint DrawsOffset;
    public uint Depth;
    public uint GBufferAlbedo;
    public uint GBufferNormal;
    public uint GBufferMaterial;
    public uint GBufferObjectDepth;
    public uint GBufferMotion;
    public uint AccelerationStructure;
    public Vector3 SunLight;
    public float SunLightPadding;
    public Vector3 HazeColor;
    public float HazeDensity;
    public float HazeStart;
    public float HazeMax;
    public float HazeHeight;
    public float HazeHeightFalloff;
    public Vector4 PreviousDepthAxis;
    public float FogRange;
    public uint FogVolume;
    public float Rain;
    public uint ClusterBuffer;
    public uint Behind;
    public uint Reflection;
    public uint ReflectionSampler;
    public float ReflectionIntensity;
    public Vector3 ShadowColor;
    public float ShadowDarkness;
    public uint Joints;
    public uint PreviousJoints;
    public uint Materials;
    public uint MaterialSampler;
    public uint GroundColor;
    public uint Water;
    public float Parallax;
    public uint DecalsOffset;
    public Vector4 GroundColorRect;
    public Vector2 WindAlong;
    public float WindSpeed;
    public float WindGust;
    public float WindTravel;
    public float PreviousWindTravel;
    public float WindTime;
    public float PreviousWindTime;
    public float LeafTurn;
    public float LeafFall;
    public uint TouchMap;
    public uint DecalClusters;
    public Vector4 TouchRect;
    public Vector4 Focus;
    public Vector2 CutTurn;
    public float HouseTop;
    public float HouseSoft;
    public Vector3 HouseMin;
    public uint CoatsOffset;
    public Vector3 HouseMax;
    public float HousePadding;
}
