using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.AccelerationStructures;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering.Coats;
using Straylight.Engine.Graphics.Rendering.Decals;
using Straylight.Engine.Graphics.Rendering.Geometry;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Rendering.Probes;
using Straylight.Engine.Graphics.Rendering.Skinning;
using Straylight.Engine.Graphics.Rendering.Sky;
using Straylight.Engine.Graphics.Resources;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Frame;

/// <summary>
/// Writes the frame's view (jittered for an upscaler), sun, lights, light clusters, draws and the bindless indices of its depth and
/// G-buffer into the frame buffer ring, after every pass has prepared and before any executes; remembers the view without its
/// jitter, and the jitter, for the next frame's view before, which a frame that starts its history afresh takes from its own.
/// </summary>
internal sealed class FrameDataWriter : IDisposable
{
    // Decals, coats and draw records start on a 16-byte boundary, as their matrices and vectors are read in fours.
    private const int RowAlignment = 16;

    // The bits of FrameData.Cut.
    private const uint CutRoom = 1;
    private const uint CutHouse = 2;

    private readonly LightClusters _clusters = new LightClusters();
    private readonly FrameBufferRing _frames;
    private GpuDraw[] _draws = new GpuDraw[256];
    private GpuIndoor[] _indoors = new GpuIndoor[16];
    private Matrix4x4 _previousViewProjection;
    private Vector2 _previousJitter;
    private Vector4 _previousDepthAxis;
    private uint _number;
    private Wind _wind;
    private double _windTime;

    public FrameDataWriter(GraphicsDevice device, int framesInFlight)
    {
        _frames = new FrameBufferRing(device, framesInFlight, BufferUsage.ShaderRead, "Frame data");
    }

    /// <summary>The CPU's light clusters of the last frame written.</summary>
    public LightClusters Clusters
    {
        get { return _clusters; }
    }

    /// <summary>Moves to the next frame in flight and returns its slot.</summary>
    public int Advance()
    {
        return _frames.Advance();
    }

    public GpuBuffer Write(RenderContext context)
    {
        CameraSetup camera = context.Camera;
        CameraView view = context.View;
        ClusterSlicing slicing = ClusterSlicing.Of(camera.Projection);
        ReadOnlySpan<byte> rangeBytes = ReadOnlySpan<byte>.Empty;
        ReadOnlySpan<byte> indexBytes = ReadOnlySpan<byte>.Empty;
        GpuBuffer? culled = context.LightClusterBuffer;
        if (culled == null)
        {
            _clusters.Build(camera.Projection, view, context.LightSpheres);
            slicing = _clusters.Slicing;
            rangeBytes = MemoryMarshal.AsBytes(_clusters.Ranges);
            indexBytes = MemoryMarshal.AsBytes(_clusters.Indices);
        }
        ReadOnlySpan<byte> lightBytes = MemoryMarshal.AsBytes(context.Lights);
        ReadOnlySpan<byte> shadowBytes = MemoryMarshal.AsBytes(context.Shadows);
        int lightsOffset = FrameData.Size;
        int shadowsOffset = lightsOffset + lightBytes.Length;
        int clustersOffset = shadowsOffset + shadowBytes.Length;
        int indicesOffset = clustersOffset + rangeBytes.Length;
        int indoorsOffset = indicesOffset + indexBytes.Length;
        int indoorCount = CollectIndoors(context.Scene.Indoors, context.Odd);
        ReadOnlySpan<GpuIndoor> indoors = new ReadOnlySpan<GpuIndoor>(_indoors, 0, indoorCount);
        ReadOnlySpan<byte> indoorBytes = MemoryMarshal.AsBytes(indoors);

        Vector4 depthAxis = view.DepthAxis;
        Vector3 viewDirection = new Vector3(depthAxis.X, depthAxis.Y, depthAxis.Z);
        int drawCount = CollectDraws(context, viewDirection);
        ReadOnlySpan<GpuDraw> draws = new ReadOnlySpan<GpuDraw>(_draws, 0, drawCount);
        ReadOnlySpan<byte> drawBytes = MemoryMarshal.AsBytes(draws);
        ReadOnlySpan<GpuDecal> decals = new ReadOnlySpan<GpuDecal>(context.Decals, 0, context.DecalCount);
        ReadOnlySpan<byte> decalBytes = MemoryMarshal.AsBytes(decals);
        int decalsOffset = AlignUp(indoorsOffset + indoorBytes.Length, RowAlignment);
        ReadOnlySpan<GpuCoat> coats = new ReadOnlySpan<GpuCoat>(context.Coats, 0, context.CoatCount);
        ReadOnlySpan<byte> coatBytes = MemoryMarshal.AsBytes(coats);
        int coatsOffset = AlignUp(decalsOffset + decalBytes.Length, RowAlignment);
        int drawsOffset = AlignUp(coatsOffset + coatBytes.Length, RowAlignment);
        int size = drawsOffset + drawBytes.Length;

        if (context.ResetsHistory)
        {
            _previousViewProjection = view.ViewProjection;
            _previousJitter = context.Jitter;
            _previousDepthAxis = depthAxis;
        }

        FrameData data = new FrameData();
        WriteView(ref data, context, depthAxis, slicing);
        WriteLights(ref data, context, lightsOffset, shadowsOffset, clustersOffset, indicesOffset);
        WriteAir(ref data, context);
        WriteTargets(ref data, context);
        data.GroundColor = LightGatherPass.GetIndexOrNone(context.Textures, context.Scene.GroundColor);
        data.GroundColorRect = context.Scene.GroundColorRect;
        WriteWind(ref data, context);

        // Ray Reconstruction asks for samples that hold no pattern, so a denoised frame's noise is drawn afresh by its number.
        data.NoiseFrame = GpuLight.None;
        if (context.Denoises)
        {
            data.NoiseFrame = _number;
        }

        _number++;
        data.IndoorCount = (uint)indoorCount;
        data.IndoorsOffset = (uint)indoorsOffset;
        WriteCutaway(ref data, context.Scene);
        data.DecalsOffset = (uint)decalsOffset;
        data.DecalClusters = GetBindlessIndex(context.DecalClusterBuffer);
        data.CoatsOffset = (uint)coatsOffset;
        data.DrawsOffset = (uint)drawsOffset;
        _previousDepthAxis = depthAxis;
        _previousViewProjection = view.ViewProjection;
        _previousJitter = context.Jitter;

        GpuBuffer frame = _frames.Get(size);
        ReadOnlySpan<FrameData> header = new ReadOnlySpan<FrameData>(in data);
        ReadOnlySpan<byte> headerBytes = MemoryMarshal.AsBytes(header);
        frame.Write(headerBytes);
        frame.Write(lightBytes, lightsOffset);
        frame.Write(shadowBytes, shadowsOffset);
        frame.Write(rangeBytes, clustersOffset);
        frame.Write(indexBytes, indicesOffset);
        frame.Write(indoorBytes, indoorsOffset);
        frame.Write(decalBytes, decalsOffset);
        frame.Write(coatBytes, coatsOffset);
        frame.Write(drawBytes, drawsOffset);
        return frame;
    }

    public void Dispose()
    {
        _frames.Dispose();
    }

    // The whole rows of the table; one with a number that is not finite is left out and counted.
    private int CollectIndoors(IndoorVolumes table, OddNumbers odd)
    {
        int count = table.Count;
        if (_indoors.Length < count)
        {
            int capacity = TableArrays.Grown(_indoors.Length, count);
            _indoors = new GpuIndoor[capacity];
        }

        int whole = 0;
        for (int row = 0; row < count; row++)
        {
            if (!table.IsWhole(row))
            {
                odd.IndoorVolumes++;
                continue;
            }

            _indoors[whole].Min = table.Min[row];
            _indoors[whole].Ambient = table.Ambient[row];
            _indoors[whole].Max = table.Max[row];
            _indoors[whole].Turn = table.Turn[row];
            whole++;
        }

        return whole;
    }

    private static void WriteCutaway(ref FrameData data, RenderScene scene)
    {
        Cutaway cut = scene.Cutaway;
        data.Cut = 0;
        if (!Finite.Is(cut.Turn))
        {
            return;
        }

        data.CutTurn = new Vector2(cut.Turn, MathF.Sqrt(MathF.Max(0, 1 - (cut.Turn * cut.Turn))));
        if (cut.OpensRoom && Finite.Is(cut.RoomMin) && Finite.Is(cut.RoomMax) && Finite.Is(cut.OutsideMuted))
        {
            data.Cut = CutRoom;
            data.CutMin = cut.RoomMin;
            data.CutMax = cut.RoomMax;
            data.CutMuted = cut.OutsideMuted;
        }

        if (cut.OpensHouse && Finite.Is(cut.HouseMin) && Finite.Is(cut.HouseMax) && Finite.Is(cut.Top) && Finite.Is(cut.Soft))
        {
            data.Cut |= CutHouse;
            data.HouseMin = cut.HouseMin;
            data.HouseMax = cut.HouseMax;
            data.HouseTop = cut.Top;
            data.HouseSoft = cut.Soft;
        }
    }

    private void WriteView(ref FrameData data, RenderContext context, Vector4 depthAxis, ClusterSlicing slicing)
    {
        CameraView view = context.View;
        CameraView jittered = view.Jittered(context.Jitter, context.RenderWidth, context.RenderHeight);
        Matrix4x4 viewProjection = jittered.ViewProjection;
        Matrix4x4 inverseViewProjection;
        Matrix4x4.Invert(viewProjection, out inverseViewProjection);
        Matrix4x4 cameraWorld;
        Matrix4x4.Invert(view.View, out cameraWorld);
        data.ViewProjection = viewProjection;
        data.InverseViewProjection = inverseViewProjection;
        data.DepthAxis = depthAxis;
        data.PreviousDepthAxis = _previousDepthAxis;
        data.PreviousViewProjection = _previousViewProjection;
        data.TargetSize = new Vector2(context.RenderWidth, context.RenderHeight);
        data.Jitter = context.Jitter;
        data.PreviousJitter = _previousJitter;
        data.CameraPosition = cameraWorld.Translation;
        data.NearPlane = context.Camera.Projection.NearPlane;
        data.SliceScale = slicing.Scale;
        data.SliceBias = slicing.Bias;
        data.LogarithmicSlices = 0;
        if (slicing.Logarithmic)
        {
            data.LogarithmicSlices = 1;
        }

        DepthFade fade = context.DepthFade;
        data.FocusDepth = 0;
        if (context.HasFocus)
        {
            Vector4 focus = new Vector4(context.Focus, 1);
            data.FocusDepth = Vector4.Dot(focus, depthAxis);
        }

        data.NearStart = fade.NearStart;
        data.NearEnd = fade.NearEnd;
        data.NearAmount = fade.NearAmount;
        data.NearBurn = fade.NearBurn;
        data.FarStart = fade.FarStart;
        data.FarEnd = fade.FarEnd;
        data.FarAmount = fade.FarAmount;
    }

    private static void WriteLights(ref FrameData data, RenderContext context, int lightsOffset, int shadowsOffset, int clustersOffset, int indicesOffset)
    {
        LightingMood mood = context.Mood;
        DirectionalLight directional = DirectionalLight.Of(mood);
        data.SunDirection = Vector3.Normalize(directional.Direction);
        data.SunLight = directional.Light;
        data.Ambient = mood.Ambient;
        data.LightCount = (uint)context.LightCount;
        data.ClustersOffset = (uint)clustersOffset;
        data.IndicesOffset = (uint)indicesOffset;
        data.ShadowsOffset = (uint)shadowsOffset;
        data.ClusterBuffer = GpuLight.None;

        // The light cull pass's clusters start its buffer, ranges and then lights; the CPU's follow the shadows in this one.
        GpuBuffer? culled = context.LightClusterBuffer;
        if (culled != null)
        {
            data.ClusterBuffer = culled.BindlessIndex;
            data.ClustersOffset = 0;
            data.IndicesOffset = LightCullPass.IndicesOffset;
        }

        data.SunShadow = context.SunShadow;
        data.ShadowAtlas = context.ShadowAtlas;
        data.ShadowColor = mood.ShadowColor;
        data.ShadowDarkness = mood.ShadowDarkness;
        data.Probes = GpuLight.None;
        ProbeGrid probes = context.Probes;
        if (context.HasProbes && probes.Buffer != null)
        {
            data.Probes = probes.Buffer.BindlessIndex;
            data.ProbeMin = probes.Min;
            data.ProbeSize = probes.Size;
            data.ProbeCountX = (uint)probes.CountX;
            data.ProbeCountY = (uint)probes.CountY;
            data.ProbeCountZ = (uint)probes.CountZ;
        }
        data.RayShadows = GpuLight.None;
        data.RayOcclusion = GpuLight.None;
        data.AccelerationStructure = BindlessIndex.None;
        GpuTexture? rayShadows = context.RayShadows;
        GpuTexture? rayOcclusion = context.RayOcclusion;
        GpuAccelerationStructure? scene = context.AccelerationStructure;
        if (rayShadows != null && rayOcclusion != null && scene != null)
        {
            data.RayShadows = rayShadows.BindlessIndex;
            data.RayOcclusion = rayOcclusion.BindlessIndex;
            data.AccelerationStructure = scene.BindlessIndex;
        }
        data.AmbientOcclusion = mood.AmbientOcclusion;
        data.AmbientOcclusionRadius = mood.AmbientOcclusionRadius;
        data.ContactShadowLength = mood.ContactShadowLength;
        data.Reflection = LightGatherPass.GetIndexOrNone(context.Textures, mood.Reflection);
        data.ReflectionSampler = context.Sampler.BindlessIndex;
        data.ReflectionIntensity = mood.ReflectionIntensity;
        data.Joints = GpuLight.None;
        data.PreviousJoints = GpuLight.None;
        data.Materials = context.Materials.Buffer.BindlessIndex;
        data.MaterialSampler = context.MaterialSampler.BindlessIndex;
        GpuBuffer? joints = context.Joints;
        GpuBuffer? previousJoints = context.PreviousJoints;
        if (joints != null)
        {
            data.Joints = joints.BindlessIndex;
        }

        if (previousJoints != null)
        {
            data.PreviousJoints = previousJoints.BindlessIndex;
        }
    }

    private static void WriteAir(ref FrameData data, RenderContext context)
    {
        LightingMood mood = context.Mood;
        data.FogColor = mood.FogColor;
        data.FogDensity = mood.FogDensity;
        data.FogAnisotropy = mood.FogAnisotropy;
        data.FogHeight = mood.FogHeight;
        data.FogHeightFalloff = mood.FogHeightFalloff;
        data.FogRange = mood.FogRange;
        data.FogVolume = GpuLight.None;
        GpuBuffer? fogVolume = context.FogVolume;
        if (fogVolume != null)
        {
            data.FogVolume = fogVolume.BindlessIndex;
        }
        data.Rain = mood.Rain;
        data.HazeColor = Vector3.Lerp(mood.HazeColor, mood.SkyHorizon, mood.HazeFromSky);
        data.HazeDensity = mood.HazeDensity;
        data.HazeStart = mood.HazeStart;
        data.HazeMax = mood.HazeMax;
        data.HazeHeight = mood.HazeHeight;
        data.HazeHeightFalloff = mood.HazeHeightFalloff;
    }

    // The wind now and as it stood the frame before, so what sways has true motion.
    private void WriteWind(ref FrameData data, RenderContext context)
    {
        LightingMood mood = context.Mood;
        double time = context.Scene.Time;
        Wind before = _wind;
        _wind.Follow(mood, time, _windTime);
        _windTime = time;
        if (context.ResetsHistory)
        {
            before = _wind;
        }

        context.Wind = _wind;
        data.WindAlong = _wind.Along;
        data.WindSpeed = _wind.Speed;
        data.WindGust = _wind.Gusts;
        data.WindTravel = _wind.Travel;
        data.PreviousWindTravel = before.Travel;
        data.WindTime = _wind.Time;
        data.PreviousWindTime = before.Time;
        data.LeafTurn = mood.LeafTurn;
        data.LeafFall = mood.LeafFall;
        data.TouchMap = context.TouchMap;
        data.TouchRect = context.TouchRect;
        if (context.HasFocus)
        {
            data.Focus = new Vector4(context.Focus, context.FocusReach);
        }
    }

    private static void WriteTargets(ref FrameData data, RenderContext context)
    {
        ScreenTargets targets = context.Targets;
        GBuffer gBuffer = targets.GBuffer;
        data.ClampSampler = context.ClampSampler.BindlessIndex;
        data.ScreenShadows = targets.ScreenShadows.BindlessIndex;
        data.Depth = targets.Depth.BindlessIndex;
        data.GBufferAlbedo = gBuffer.Albedo.BindlessIndex;
        data.GBufferNormal = gBuffer.Normal.BindlessIndex;
        data.GBufferMaterial = gBuffer.Material.BindlessIndex;
        data.GBufferObjectDepth = gBuffer.ObjectDepth.BindlessIndex;
        data.GBufferMotion = gBuffer.Motion.BindlessIndex;
        data.Water = context.Water;
        if (context.Parallax)
        {
            data.Parallax = 1;
        }

        data.Behind = GpuLight.None;
        GpuTexture? behind = targets.Behind;
        if (behind != null)
        {
            data.Behind = behind.BindlessIndex;
        }
    }

    private static uint GetBindlessIndex(GpuBuffer? buffer)
    {
        if (buffer == null)
        {
            return BindlessIndex.None;
        }

        return buffer.BindlessIndex;
    }

    private static int AlignUp(int offset, int alignment)
    {
        return (offset + alignment - 1) / alignment * alignment;
    }

    /// <summary>A record for every draw, in the order of the context's draws, so a draw's number is its place there; returns how many.</summary>
    private int CollectDraws(RenderContext context, Vector3 viewDirection)
    {
        DrawList list = context.Draws;
        if (_draws.Length < list.Count)
        {
            _draws = new GpuDraw[(int)BitOperations.RoundUpToPowerOf2((uint)list.Count)];
        }

        MeshInstances meshes = context.Scene.Meshes;
        MeshTable meshTable = context.Meshes;
        MaterialTable materials = context.Materials;
        TextureTable textures = context.Textures;
        Matrix4x4[] previousWorlds = context.PreviousWorlds;
        ReadOnlySpan<BatchDraw> batches = context.Batches;
        uint white = context.White.BindlessIndex;
        for (int index = 0; index < list.Count; index++)
        {
            int row = list.Row[index];
            int partNumber = list.Part[index];
            MeshHandle mesh = list.Mesh[index];
            ReadOnlySpan<MeshPart> parts = meshTable.GetParts(mesh);
            MeshPart part = parts[partNumber];
            Bounds box = list.Box[index];
            ref GpuDraw record = ref _draws[index];
            record.BaseColor = part.BaseColor;
            record.OutlineColor = Vector4.Zero;
            record.Scales = 0;
            uint flags = 0;
            int batchIndex = list.Batch[index];
            record.Skin = 0;
            record.SkinShape = 0;
            record.BlendsOffset = 0;
            record.FirstCopy = 0;
            record.Morphs = GpuLight.None;
            record.Carrier = GpuDraw.NoDecals;
            record.Coat = GpuDraw.NoCoat;
            record.SetSway(SwayProfile.Still);
            SkinnedCopyDraw skinned;
            if (context.TryGetSkinnedCopies(index, out skinned))
            {
                // Each copy places the part's own box, as for a batch; the vertex shader poses the part by the copy's joints.
                ReadOnlySpan<Bounds> partBoxes = meshTable.GetPartBoxes(mesh);
                ReadOnlySpan<PartSkin> skins = meshTable.GetSkins(mesh);
                ref readonly PartSkin skin = ref skins[partNumber];
                box = partBoxes[partNumber];
                record.World = Matrix4x4.Identity;
                record.PreviousWorld = Matrix4x4.Identity;
                flags = (uint)skinned.Flags;
                if (skinned.Outline.W > 0)
                {
                    record.OutlineColor = new Vector4(skinned.Outline.X, skinned.Outline.Y, skinned.Outline.Z, 1);
                }

                record.Skin = skin.Start;
                record.SkinShape = (uint)skin.Influences | ((uint)skin.Method << 8) | ((uint)skinned.MaxWeights << 16);
                record.BlendsOffset = skin.BlendsOffset;
                record.FirstCopy = (uint)skinned.First;
                record.Morphs = skin.MorphsOffset;
            }
            else if (batchIndex >= 0)
            {
                // Each copy places the part's own box, so its centre stays the mesh's and the shader moves it.
                BatchDraw batch = batches[batchIndex];
                Matrix4x4 sized = Matrix4x4.CreateScale(batch.MiddleScale);
                ReadOnlySpan<Bounds> partBoxes = meshTable.GetPartBoxes(mesh);
                box = partBoxes[partNumber].Transform(sized);
                record.World = Matrix4x4.Identity;
                record.PreviousWorld = Matrix4x4.Identity;
                record.Scales = batch.Scales;
                record.SetSway(context.Scene.InstanceBatches.Sway[batch.Row]);
            }
            else
            {
                record.World = meshes.World[row];
                record.PreviousWorld = previousWorlds[row];
                record.Carrier = (uint)meshes.Carrier[row];
                record.Coat = (uint)list.Coat[index];
                // A row drawn here is no instanced skin, whatever its row asks for: one whose pose cannot move its mesh is
                // drawn unposed, and the shaders would read skinned copies it has none of.
                MeshFlags plain = meshes.Flags[row] & ~MeshFlags.InstancedSkin;
                flags = (uint)plain;
                Vector4 outline = meshes.Outline[row];
                if (outline.W > 0 && Finite.Is(outline))
                {
                    record.OutlineColor = new Vector4(outline.X, outline.Y, outline.Z, 1);
                }
            }

            ref readonly VertexPlace vertices = ref list.Vertices[index];
            record.Vertices = GetBindlessIndex(vertices.Buffer);
            record.Positions = vertices.Positions;
            record.PreviousPositions = vertices.PreviousPositions;
            record.Attributes = vertices.Attributes;
            record.Sway = vertices.Sway;
            record.FirstVertex = (uint)part.FirstVertex;
            record.Texture = white;
            if (!part.Texture.IsNone)
            {
                record.Texture = textures.GetIndex(part.Texture);
            }

            record.Material = materials.GetPlace(list.Material[index]);
            record.Flags = flags;
            record.Indices = GetBindlessIndex(list.Indices[index]);
            record.Center = box.Center;
            record.Wholeness = ObjectDepth.Wholeness(box, viewDirection);
            record.FirstIndex = (uint)list.FirstIndex[index];
        }

        return list.Count;
    }
}
