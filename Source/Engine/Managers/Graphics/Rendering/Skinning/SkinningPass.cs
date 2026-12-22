using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Skinning;

/// <summary>
/// Poses the skinned parts of the meshes whose rows name a pose: uploads the scene's palette once a frame (<see cref="JointBuffers"/>),
/// and for each posed mesh the camera or a shadow sees runs Skinning.hlsl over the skinned parts of the level it draws, into
/// positions and attributes kept by the mesh's id, which every later pass draws as it draws a rigid mesh. A posed mesh has two
/// sets of positions, used in turn, so those of the frame before stay readable for its motion; a pose unchanged since the frame
/// before is not skinned again. A mesh's buffers stay while its row names a pose, seen or not, and go with the row. A row flagged
/// <see cref="MeshFlags.InstancedSkin"/> takes neither: its skinned parts join the frame's instanced skins
/// (<see cref="SkinnedCopies"/>), posed by the vertex shader as they are drawn, from where its joints lie now and the frame before.
/// </summary>
internal sealed class SkinningPass : IDisposable
{
    /// <summary>The most joints that move a vertex.</summary>
    public const int MostWeights = 8;

    private const int GroupSize = 64;

    private readonly GraphicsDevice _device;
    private readonly MeshTable _meshes;
    private readonly GpuPipeline _pipeline;
    private readonly JointBuffers _joints;
    private readonly SkinnedCopies _copies;
    private readonly MeshHistory _history;
    private readonly Dictionary<int, PosedMesh> _posed = new Dictionary<int, PosedMesh>();
    private SkinningConstants[] _work = new SkinningConstants[64];
    private GpuBuffer[] _outputs = new GpuBuffer[128];
    private int _workCount;
    private int[] _gone = new int[16];
    private int _frame;

    // Whether a pose of the frame holds a number that is not finite, so the poses are checked one by one.
    private bool _oddPoses;

    public SkinningPass(GraphicsDevice device, ShaderLibrary shaders, MeshTable meshes, MeshHistory history, int framesInFlight)
    {
        _device = device;
        _meshes = meshes;
        _history = history;
        _joints = new JointBuffers(device, framesInFlight);
        _copies = new SkinnedCopies(device, framesInFlight);
        ShaderBytecode shader = shaders.Load("Skinning", "ComputeMain");
        ComputePipelineDescription description = new ComputePipelineDescription(shader);
        description.Name = "Skinning";
        _pipeline = device.CreateComputePipeline(description);
    }

    /// <summary>Uploads the palette's joints for its frame and tells it a view is drawn from it.</summary>
    public void Prepare(RenderContext context)
    {
        _frame++;
        _workCount = 0;
        _copies.Begin();
        SkinPalette skins = context.Scene.Skins;
        _joints.Upload(skins);
        _oddPoses = !skins.IsWhole();
        skins.MarkDrawn();
        context.Joints = _joints.Current;
        context.PreviousJoints = _joints.Previous;
    }

    /// <summary>Keeps the buffers of a posed mesh no view sees this frame.</summary>
    public void Keep(int id)
    {
        PosedMesh? posed;
        if (_posed.TryGetValue(id, out posed))
        {
            posed.LastUsed = _frame;
        }
    }

    /// <summary>
    /// Poses the row's mesh at the level as its pose holds it, queuing its skinned parts there unless they hold that pose already,
    /// and returns where its skinned parts' vertices are; false, for the bind pose, when the row names no pose, its mesh has no
    /// skin, its pose has fewer joints or morph weights than the mesh's skins read, or the pose holds a number that is not finite.
    /// </summary>
    public bool TryPose(RenderContext context, int row, MeshHandle mesh, int level, bool inView, out PosedVertices vertices)
    {
        vertices = new PosedVertices();
        MeshInstances meshes = context.Scene.Meshes;
        SkinPalette skins = context.Scene.Skins;
        int pose = meshes.Pose[row];
        GpuBuffer? joints = _joints.Current;
        if (pose < 0 || pose >= skins.Count || joints == null)
        {
            return false;
        }

        ReadOnlySpan<PartSkin> partSkins = _meshes.GetSkins(mesh);
        if (!Fits(partSkins, skins, pose))
        {
            return false;
        }

        if (_oddPoses && !skins.IsWhole(pose))
        {
            context.Odd.Poses++;
            return false;
        }

        ref readonly MeshBuffers buffers = ref _meshes.GetBuffers(mesh);
        GpuBuffer? source = buffers.Positions;
        if (source == null)
        {
            return false;
        }

        int id = meshes.Id[row];
        PosedMesh? posed;
        if (!_posed.TryGetValue(id, out posed))
        {
            posed = new PosedMesh();
            _posed[id] = posed;
        }

        if (!ReferenceEquals(posed.Source, source))
        {
            posed.Make(_device, source, buffers.VertexCount);
        }

        posed.LastUsed = _frame;
        int maxWeights = MaxWeights(level, context.MaxSkinWeights);
        int method = meshes.Method[row];
        bool skin = posed.Advance(skins.Frame, skins.Changed[pose], level, maxWeights, method);
        int previous = posed.Current;
        if (skin)
        {
            previous = posed.Swap(skins.Frame, level, maxWeights, method);
        }

        if (context.ResetsHistory)
        {
            previous = posed.Current;
        }

        GpuBuffer positions = posed.Positions[posed.Current];
        GpuBuffer attributes = posed.Attributes!;
        vertices.Positions = positions.BindlessIndex;
        vertices.PreviousPositions = posed.Positions[previous].BindlessIndex;
        vertices.Attributes = attributes.BindlessIndex;
        if (skin)
        {
            Queue(mesh, level, partSkins, buffers, positions, attributes, skins, pose, maxWeights, method, joints);
            context.Statistics.Skinned++;
        }

        context.Statistics.Posed++;
        if (inView)
        {
            skins.Seen[pose] = true;
        }

        return true;
    }

    /// <summary>
    /// Adds the skinned parts of the row's mesh at the level to the frame's instanced skins, posed as its pose holds it, seen by the
    /// camera or not; false, for the row to be drawn as any posed row, when its pose can't move the mesh (as for
    /// <see cref="TryPose"/>) or a method is forced on it, which instanced skins don't take.
    /// </summary>
    public bool TryAddCopies(RenderContext context, int row, MeshHandle mesh, int level, bool inView, in Matrix4x4 world, in Matrix4x4 previousWorld)
    {
        MeshInstances meshes = context.Scene.Meshes;
        SkinPalette skins = context.Scene.Skins;
        int pose = meshes.Pose[row];
        if (pose < 0 || pose >= skins.Count || _joints.Current == null || meshes.Method[row] >= 0)
        {
            return false;
        }

        ReadOnlySpan<PartSkin> partSkins = _meshes.GetSkins(mesh);
        if (!Fits(partSkins, skins, pose))
        {
            return false;
        }

        if (_oddPoses && !skins.IsWhole(pose))
        {
            // The row is then tried as any posed row, which counts the pose.
            return false;
        }

        int id = meshes.Id[row];
        GpuSkinnedCopy copy = new GpuSkinnedCopy();
        copy.Place(world, previousWorld);
        copy.Joints = JointBuffers.GetJointsOffset(skins, pose);
        copy.Scales = _joints.GetScalesOffset(skins, pose);
        copy.Morphs = _joints.GetMorphsOffset(skins, pose);
        uint previousJoints;
        uint previousScales;
        uint previousMorphs;
        bool before = _history.TryGetPoseBefore(id, skins.Frame, out previousJoints, out previousScales, out previousMorphs);
        copy.PreviousJoints = JointBuffers.None;
        copy.PreviousScales = JointBuffers.None;
        copy.PreviousMorphs = JointBuffers.None;
        if (before && _joints.Previous != null && !context.ResetsHistory)
        {
            copy.PreviousJoints = previousJoints;
            copy.PreviousScales = previousScales;
            copy.PreviousMorphs = previousMorphs;
        }

        _history.KeepPose(id, skins.Frame, copy.Joints, copy.Scales, copy.Morphs);
        MeshFlags flags = meshes.Flags[row];
        bool seen = inView && (flags & (MeshFlags.ShadowOnly | MeshFlags.OutlineOnly)) == 0;
        Vector3 center = new Vector3(meshes.BoundsX[row], meshes.BoundsY[row], meshes.BoundsZ[row]);
        Vector3 radius = new Vector3(meshes.BoundsRadius[row]);
        Bounds reach = new Bounds(center - radius, center + radius);
        Vector4 outline = meshes.Outline[row];
        if (!Finite.Is(outline))
        {
            // An outline that is not finite is not drawn; kept, each copy would also be gathered apart, as it equals no other.
            outline = Vector4.Zero;
        }

        int maxWeights = MaxWeights(level, context.MaxSkinWeights);
        ReadOnlySpan<MeshPart> parts = _meshes.GetParts(mesh);
        ReadOnlySpan<int> levelParts = _meshes.GetLevelParts(mesh, level);
        for (int at = 0; at < levelParts.Length; at++)
        {
            int partNumber = levelParts[at];
            if (!partSkins[partNumber].IsSkinned || parts[partNumber].IndexCount == 0)
            {
                continue;
            }

            MaterialHandle material = meshes.GetMaterial(row, partNumber);
            _copies.Add(mesh, partNumber, material, outline, flags, maxWeights, copy, reach, seen);
        }

        if (inView)
        {
            skins.Seen[pose] = true;
        }

        context.Statistics.InstancedSkins++;
        return true;
    }

    /// <summary>Adds a draw for each gathering of the frame's instanced skins, after the rows' draws.</summary>
    public void AddDraws(RenderContext context)
    {
        context.SkinDrawStart = context.Draws.Count;
        _copies.AddDraws(context);
    }

    /// <summary>The frame's instanced skins as they were laid out, which each of their draws names by its first and its count.</summary>
    public ReadOnlySpan<GpuSkinnedCopy> Copies
    {
        get { return _copies.LaidOut; }
    }

    /// <summary>The positions the mesh of that id is drawn from this frame in its pose; false for a mesh not posed.</summary>
    public bool TryGetPositions(int id, out GpuBuffer? positions)
    {
        positions = null;
        PosedMesh? posed;
        if (!_posed.TryGetValue(id, out posed) || !posed.Posed)
        {
            return false;
        }

        positions = posed.Positions[posed.Current];
        return true;
    }

    /// <summary>Releases the buffers of meshes no longer posed, then poses every queued part from the frame's joints.</summary>
    public void Execute(RenderContext context)
    {
        ReleaseUnused();
        if (_workCount == 0)
        {
            return;
        }

        CommandList commands = context.Commands;
        // A mesh's parts follow one another and write the same buffers, each its own vertices, so each buffer needs one barrier.
        for (int index = 0; index < _workCount * 2; index++)
        {
            if (index < 2 || !ReferenceEquals(_outputs[index], _outputs[index - 2]))
            {
                commands.Barrier(_outputs[index], ResourceState.ShaderWrite);
            }
        }

        commands.SetPipeline(_pipeline);
        for (int index = 0; index < _workCount; index++)
        {
            ref readonly SkinningConstants constants = ref _work[index];
            commands.PushConstants(constants);
            int groups = ((int)constants.VertexCount + GroupSize - 1) / GroupSize;
            commands.Dispatch(groups);
        }

        for (int index = 0; index < _workCount * 2; index++)
        {
            if (index < 2 || !ReferenceEquals(_outputs[index], _outputs[index - 2]))
            {
                commands.Barrier(_outputs[index], ResourceState.ShaderRead);
            }
        }
    }

    public void Dispose()
    {
        foreach (KeyValuePair<int, PosedMesh> entry in _posed)
        {
            entry.Value.Dispose();
        }

        _posed.Clear();
        _copies.Dispose();
        _joints.Dispose();
        _pipeline.Dispose();
    }

    /// <summary>The most joints a vertex blends at the level: the setting's, halved at each level from the second, at least one.</summary>
    internal static int MaxWeights(int level, int setting)
    {
        int halved = MostWeights >> Math.Min(level, 3);
        int most = Math.Min(setting, halved);
        return Math.Max(1, most);
    }

    /// <summary>Whether the mesh has a skin and the pose holds every joint and morph weight its skins read.</summary>
    private static bool Fits(ReadOnlySpan<PartSkin> partSkins, SkinPalette skins, int pose)
    {
        bool skinned = false;
        for (int part = 0; part < partSkins.Length; part++)
        {
            ref readonly PartSkin skin = ref partSkins[part];
            if (!skin.IsSkinned)
            {
                continue;
            }

            if (skin.JointCount > skins.JointCount[pose] || skin.MorphCount > skins.MorphCount[pose])
            {
                return false;
            }

            skinned = true;
        }

        return skinned;
    }

    private void Queue(MeshHandle mesh, int level, ReadOnlySpan<PartSkin> partSkins, in MeshBuffers buffers, GpuBuffer positions, GpuBuffer attributes, SkinPalette skins, int pose, int maxWeights, int method, GpuBuffer joints)
    {
        ReadOnlySpan<MeshPart> parts = _meshes.GetParts(mesh);
        ReadOnlySpan<int> levelParts = _meshes.GetLevelParts(mesh, level);
        uint jointsOffset = JointBuffers.GetJointsOffset(skins, pose);
        uint scalesOffset = _joints.GetScalesOffset(skins, pose);
        uint morphsOffset = _joints.GetMorphsOffset(skins, pose);
        for (int at = 0; at < levelParts.Length; at++)
        {
            int partNumber = levelParts[at];
            ref readonly PartSkin skin = ref partSkins[partNumber];
            MeshPart part = parts[partNumber];
            if (!skin.IsSkinned || part.VertexCount == 0)
            {
                continue;
            }

            if (_workCount == _work.Length)
            {
                Array.Resize(ref _work, _work.Length * 2);
                Array.Resize(ref _outputs, _work.Length * 2);
            }

            uint partMethod = (uint)skin.Method;
            if (method >= 0)
            {
                partMethod = (uint)method;
            }

            ref SkinningConstants constants = ref _work[_workCount];
            constants.Source = buffers.PositionsIndex;
            constants.Skin = skin.Buffer!.BindlessIndex;
            constants.Joints = joints.BindlessIndex;
            constants.JointsOffset = jointsOffset;
            constants.ScalesOffset = scalesOffset;
            constants.Output = positions.BindlessIndex;
            constants.VertexCount = (uint)part.VertexCount;
            constants.Influences = (uint)skin.Influences;
            constants.MaxWeights = (uint)maxWeights;
            constants.Method = partMethod;
            constants.BlendsOffset = skin.BlendsOffset;
            constants.MorphsOffset = skin.MorphsOffset;
            constants.MorphWeightsOffset = morphsOffset;
            constants.SourceAttributes = buffers.AttributesIndex;
            constants.OutputAttributes = attributes.BindlessIndex;
            constants.FirstVertex = (uint)part.FirstVertex;
            _outputs[_workCount * 2] = positions;
            _outputs[(_workCount * 2) + 1] = attributes;
            _workCount++;
        }
    }

    private void ReleaseUnused()
    {
        int gone = 0;
        foreach (KeyValuePair<int, PosedMesh> entry in _posed)
        {
            if (entry.Value.LastUsed == _frame)
            {
                continue;
            }

            if (gone == _gone.Length)
            {
                Array.Resize(ref _gone, gone * 2);
            }

            _gone[gone] = entry.Key;
            gone++;
        }

        for (int index = 0; index < gone; index++)
        {
            int id = _gone[index];
            _posed[id].Dispose();
            _posed.Remove(id);
        }
    }

    /// <summary>
    /// A posed mesh's two sets of positions, used in turn, and its attributes, each as large as the mesh's own; which set holds the
    /// pose drawn last, the palette's frame it was posed for, and the level, joints weighed and method it was skinned with.
    /// </summary>
    private sealed class PosedMesh : IDisposable
    {
        public readonly GpuBuffer[] Positions = new GpuBuffer[2];
        public GpuBuffer? Attributes;
        public GpuBuffer? Source;
        public int Current;
        public int Frame;
        public int Level;
        public int MaxWeights;
        public int Method;
        public bool Posed;
        public int LastUsed;

        /// <summary>Makes the buffers for the mesh's vertices, which hold no pose yet.</summary>
        public void Make(GraphicsDevice device, GpuBuffer source, int vertexCount)
        {
            Dispose();
            Source = source;
            Posed = false;
            Current = 0;
            for (int set = 0; set < 2; set++)
            {
                BufferDescription description = new BufferDescription(vertexCount * 12L, BufferUsage.ShaderRead | BufferUsage.ShaderWrite | BufferUsage.AccelerationStructureInput);
                description.Name = "Posed positions";
                Positions[set] = device.CreateBuffer(description);
            }

            BufferDescription attributes = new BufferDescription(vertexCount * 20L, BufferUsage.ShaderRead | BufferUsage.ShaderWrite);
            attributes.Name = "Posed attributes";
            Attributes = device.CreateBuffer(attributes);
        }

        /// <summary>
        /// Whether the pose for the palette's frame must be skinned: the first pose, a changed one, one after frames unposed, a new
        /// level (whose parts hold no pose), or other joints weighed or another method; a pose unchanged since the frame just before,
        /// or a second view of the same frame skinned the same way, stays where it is.
        /// </summary>
        public bool Advance(int frame, bool changed, int level, int maxWeights, int method)
        {
            bool sameSkinning = Level == level && MaxWeights == maxWeights && Method == method;
            if (!Posed || !sameSkinning)
            {
                return true;
            }

            if (Frame == frame)
            {
                return false;
            }

            if (Frame == frame - 1 && !changed)
            {
                Frame = frame;
                return false;
            }

            return true;
        }

        /// <summary>
        /// Moves to the other set for a pose about to be skinned and returns the set its motion starts from: the one before when it
        /// held the frame just before at the same level, else the new one itself.
        /// </summary>
        public int Swap(int frame, int level, int maxWeights, int method)
        {
            bool followsOn = Posed && Frame == frame - 1 && Level == level;
            int before = Current;
            if (Posed)
            {
                Current = 1 - Current;
            }

            Posed = true;
            Frame = frame;
            Level = level;
            MaxWeights = maxWeights;
            Method = method;
            if (!followsOn)
            {
                before = Current;
            }

            return before;
        }

        // The device releases the buffers once the GPU is done with them.
        public void Dispose()
        {
            for (int set = 0; set < 2; set++)
            {
                GpuBuffer? buffer = Positions[set];
                if (buffer != null)
                {
                    buffer.Dispose();
                }
            }

            if (Attributes != null)
            {
                Attributes.Dispose();
                Attributes = null;
            }

            Source = null;
        }
    }
}
